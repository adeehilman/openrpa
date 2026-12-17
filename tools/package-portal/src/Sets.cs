using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PackagePortal;

public record SetEntry(string Id, string Version);
public record SetVersion(string Version, string Note, string By, List<SetEntry> Packages);

/// <summary>
/// Robot sets: which package versions robots install. A set is a NuGet metapackage on the feed,
/// RPA.Set.Pilot / RPA.Set.Stable, whose dependencies are exact versions ("[1.0.3]"). Every change
/// publishes a new set version, so the feed keeps the history; robots always take the newest.
/// </summary>
public class Sets
{
    public const string Prefix = "RPA.Set.";
    public static readonly string[] Channels = { "pilot", "stable" };
    private static readonly Regex VersionRule = new(@"^\d+\.\d+\.\d+$");
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private readonly Feed _feed;
    private readonly PortalConfig _c;
    public Sets(Feed feed, PortalConfig c) { _feed = feed; _c = c; }

    public static string IdOf(string channel) => Prefix + char.ToUpperInvariant(channel[0]) + channel.Substring(1).ToLowerInvariant();

    public static bool IsChannel(string channel) => Channels.Contains((channel ?? "").ToLowerInvariant());

    /// <summary>All versions of a set, newest first (empty when the set was never published).</summary>
    public async Task<List<SetVersion>> History(string channel, int max = 15)
    {
        var id = IdOf(channel);
        var versions = (await _feed.Versions(id) ?? new List<string>())
            .Where(v => VersionRule.IsMatch(v)).Select(Version.Parse).OrderByDescending(v => v).Take(max).ToList();
        var result = new List<SetVersion>();
        foreach (var v in versions)
        {
            var tmp = Path.GetTempFileName();
            try
            {
                if (await _feed.Download(id, v.ToString(3), tmp)) result.Add(Read(tmp, v.ToString(3)));
            }
            finally { File.Delete(tmp); }
        }
        return result;
    }

    public async Task<SetVersion> Current(string channel) => (await History(channel, 1)).FirstOrDefault();

    private static SetVersion Read(string nupkg, string version)
    {
        using var zip = ZipFile.OpenRead(nupkg);
        var entry = zip.Entries.First(e => !e.FullName.Contains('/') && e.Name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        var meta = doc.Root!.Elements().First(e => e.Name.LocalName == "metadata");
        string Get(string n) => meta.Elements().FirstOrDefault(e => e.Name.LocalName == n)?.Value ?? "";
        var packages = meta.Descendants().Where(e => e.Name.LocalName == "dependency")
            .Select(d => new SetEntry((string)d.Attribute("id"), ((string)d.Attribute("version") ?? "").Trim('[', ']', ' ')))
            .OrderBy(e => e.Id).ToList();
        var description = Get("description");
        var by = Get("authors");
        return new SetVersion(version, description, by, packages);
    }

    /// <summary>Publish a new version of the set with these packages.</summary>
    public async Task<string> Publish(string channel, IEnumerable<SetEntry> packages, string note, string user)
    {
        await Gate.WaitAsync();
        try
        {
            var id = IdOf(channel);
            var versions = (await _feed.Versions(id) ?? throw new InvalidOperationException("Server paket tidak bisa dihubungi"))
                .Where(v => VersionRule.IsMatch(v)).Select(Version.Parse).OrderBy(v => v).ToList();
            var next = versions.Count == 0 ? "1.0.0" : new Version(versions[^1].Major, versions[^1].Minor, versions[^1].Build + 1).ToString(3);
            var file = Path.Combine(Path.GetTempPath(), id + "." + next + ".nupkg");
            File.WriteAllBytes(file, Build(id, next, note, user, packages.OrderBy(p => p.Id)));
            try { await _feed.Push(file); } finally { File.Delete(file); }
            File.AppendAllText(Path.Combine(_c.DataDir, "audit.log"),
                DateTime.Now.ToString("s") + "\t" + user + "\t" + id + " " + next + "\t" + note + "\t" + string.Join(", ", packages.Select(p => p.Id + " " + p.Version)) + "\n");
            return next;
        }
        finally { Gate.Release(); }
    }

    private static byte[] Build(string id, string version, string note, string user, IEnumerable<SetEntry> packages)
    {
        XNamespace ns = "http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd";
        var nuspec = new XDocument(new XDeclaration("1.0", "utf-8", null),
            new XElement(ns + "package",
                new XElement(ns + "metadata",
                    new XElement(ns + "id", id),
                    new XElement(ns + "version", version),
                    new XElement(ns + "authors", user),
                    new XElement(ns + "description", string.IsNullOrWhiteSpace(note) ? "Robot set " + id : note),
                    new XElement(ns + "tags", "openrpa-set"),
                    new XElement(ns + "dependencies",
                        new XElement(ns + "group", new XAttribute("targetFramework", ".NETFramework4.6.2"),
                            packages.Select(p => new XElement(ns + "dependency", new XAttribute("id", p.Id), new XAttribute("version", "[" + p.Version + "]"))))))));
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            void Add(string name, string text)
            {
                var e = zip.CreateEntry(name);
                using var w = new StreamWriter(e.Open(), new UTF8Encoding(false));
                w.Write(text);
            }
            Add(id + ".nuspec", nuspec.Declaration + "\n" + nuspec.Root);
            Add("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"utf-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\" /><Default Extension=\"nuspec\" ContentType=\"application/octet\" /></Types>");
            Add("_rels/.rels", "<?xml version=\"1.0\" encoding=\"utf-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Type=\"http://schemas.microsoft.com/packaging/2010/07/manifest\" Target=\"/" + id + ".nuspec\" Id=\"R1\" /></Relationships>");
        }
        return ms.ToArray();
    }
}
