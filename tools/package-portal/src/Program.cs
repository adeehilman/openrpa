using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using PackagePortal;

// RPA Package Portal: upload an activity package zip (from the AI), build it with the Activity SDK,
// check it, download it for a test, publish it to the NuGet feed (BaGetter). See README.md.

var config = PortalConfig.FromEnvironment();
if (args.Length >= 1 && args[0] == "adduser")
{
    if (args.Length != 3) { Console.WriteLine("usage: adduser <name> <password>"); return 2; }
    Users.Set(config, args[1], args[2]);
    Console.WriteLine("User " + args[1] + " saved in " + config.UsersFile);
    return 0;
}
Directory.CreateDirectory(config.BuildsDir);
Users.Bootstrap(config);

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o => { o.LoginPath = "/login"; o.ExpireTimeSpan = TimeSpan.FromHours(12); o.Cookie.Name = "rpa-portal"; });
builder.Services.AddAuthorization();
// Keep login cookies valid across container restarts.
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(config.DataDir, "keys"))).SetApplicationName("rpa-package-portal");
builder.Services.AddHttpClient();
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 20 * 1024 * 1024);
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();

var feed = new Feed(config, app.Services.GetRequiredService<IHttpClientFactory>());
var builds = new Builds(config, feed);
var sets = new Sets(feed, config);
string Who(HttpContext ctx) => ctx.User.Identity?.Name ?? "?";
IResult Fail(string message) => Results.Text(Html.PageText("Gagal", Html.Error(message)), "text/html; charset=utf-8");

app.MapGet("/login", (HttpContext ctx) => Html.Page("Login", Html.LoginForm(ctx.Request.Query["error"].Count > 0)));
app.MapPost("/login", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var name = form["name"].ToString().Trim();
    if (!Users.Check(config, name, form["password"].ToString())) return Results.Redirect("/login?error=1");
    var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, name) }, CookieAuthenticationDefaults.AuthenticationScheme);
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    return Results.Redirect("/");
});
app.MapPost("/logout", async (HttpContext ctx) => { await ctx.SignOutAsync(); return Results.Redirect("/login"); }).RequireAuthorization();

app.MapGet("/", async (HttpContext ctx) =>
{
    var packages = await feed.ListPackages();
    return Html.Page("Paket activity", Html.Home(ctx.User.Identity?.Name, packages, builds.Recent(15), feed.Error));
}).RequireAuthorization();

app.MapPost("/upload", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var file = form.Files["zip"];
    if (file == null || file.Length == 0) return Results.Text(Html.PageText("Upload", Html.Error("Pilih file zip dulu.")), "text/html; charset=utf-8");
    var version = form["version"].ToString().Trim();
    var notes = form["notes"].ToString().Trim();
    var build = await builds.Start(file, version, notes, ctx.User.Identity?.Name ?? "?");
    return Results.Redirect("/builds/" + build.Id);
}).RequireAuthorization().DisableAntiforgery();

app.MapGet("/builds/{id}", (string id, HttpContext ctx) =>
{
    var b = builds.Get(id);
    return b == null ? Results.NotFound() : Results.Text(Html.PageText("Build " + b.PackageId + " " + b.Version, Html.Build(b, builds.Log(id))), "text/html; charset=utf-8");
}).RequireAuthorization();

app.MapGet("/builds/{id}/dll", (string id) =>
{
    var b = builds.Get(id);
    var path = b == null ? null : builds.DllPath(b);
    return path == null || !File.Exists(path) ? Results.NotFound() : Results.File(path, "application/octet-stream", b.PackageId + ".dll");
}).RequireAuthorization();

app.MapGet("/builds/{id}/nupkg", (string id) =>
{
    var b = builds.Get(id);
    var path = b == null ? null : builds.NupkgPath(b);
    return path == null || !File.Exists(path) ? Results.NotFound() : Results.File(path, "application/octet-stream", Path.GetFileName(path));
}).RequireAuthorization();

app.MapPost("/builds/{id}/publish", async (string id, HttpContext ctx) =>
{
    var b = builds.Get(id);
    if (b == null) return Results.NotFound();
    await builds.Publish(b, ctx.User.Identity?.Name ?? "?");
    return Results.Redirect("/builds/" + id);
}).RequireAuthorization().DisableAntiforgery();

app.MapPost("/import", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var file = form.Files["nupkg"];
    if (file == null || file.Length == 0) return Fail("Pilih file .nupkg dulu.");
    var build = await builds.Import(file, form["notes"].ToString().Trim(), Who(ctx));
    return Results.Redirect("/builds/" + build.Id);
}).RequireAuthorization().DisableAntiforgery();

// Robot sets: add a published package to pilot, promote pilot to stable, roll a set back, remove from pilot.
app.MapGet("/sets", async () =>
{
    var data = new Dictionary<string, List<SetVersion>>();
    foreach (var ch in Sets.Channels) data[ch] = await sets.History(ch);
    return Html.Page("Set robot", Html.SetsPage(data, feed.Error));
}).RequireAuthorization();

app.MapPost("/builds/{id}/pilot", async (string id, HttpContext ctx) =>
{
    var b = builds.Get(id);
    if (b == null) return Results.NotFound();
    if (b.Status != "published") return Fail("Publish dulu ke server paket sebelum masuk set pilot.");
    try
    {
        var current = (await sets.Current("pilot"))?.Packages ?? new List<SetEntry>();
        var next = current.Where(p => !p.Id.Equals(b.PackageId, StringComparison.OrdinalIgnoreCase)).Append(new SetEntry(b.PackageId, b.Version));
        await sets.Publish("pilot", next, b.PackageId + " " + b.Version + " masuk pilot", Who(ctx));
    }
    catch (Exception ex) { return Fail(ex.Message); }
    return Results.Redirect("/sets");
}).RequireAuthorization().DisableAntiforgery();

app.MapPost("/sets/promote", async (HttpContext ctx) =>
{
    try
    {
        var pilot = await sets.Current("pilot");
        if (pilot == null || pilot.Packages.Count == 0) return Fail("Set pilot masih kosong.");
        await sets.Publish("stable", pilot.Packages, "Promote dari pilot " + pilot.Version, Who(ctx));
    }
    catch (Exception ex) { return Fail(ex.Message); }
    return Results.Redirect("/sets");
}).RequireAuthorization().DisableAntiforgery();

app.MapPost("/sets/{channel}/rollback", async (string channel, HttpContext ctx) =>
{
    if (!Sets.IsChannel(channel)) return Results.NotFound();
    var form = await ctx.Request.ReadFormAsync();
    var version = form["version"].ToString();
    try
    {
        var target = (await sets.History(channel, 100)).FirstOrDefault(v => v.Version == version);
        if (target == null) return Fail("Versi set " + version + " tidak ditemukan.");
        await sets.Publish(channel, target.Packages, "Rollback ke " + channel + " " + version, Who(ctx));
    }
    catch (Exception ex) { return Fail(ex.Message); }
    return Results.Redirect("/sets");
}).RequireAuthorization().DisableAntiforgery();

app.MapPost("/sets/pilot/remove", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var id = form["id"].ToString();
    try
    {
        var current = await sets.Current("pilot");
        if (current == null) return Results.Redirect("/sets");
        await sets.Publish("pilot", current.Packages.Where(p => !p.Id.Equals(id, StringComparison.OrdinalIgnoreCase)), id + " dikeluarkan dari pilot", Who(ctx));
    }
    catch (Exception ex) { return Fail(ex.Message); }
    return Results.Redirect("/sets");
}).RequireAuthorization().DisableAntiforgery();

app.MapGet("/health", () => Results.Text("ok"));

Console.WriteLine("RPA Package Portal: feed " + config.FeedUrl + ", SDK " + config.SdkDir + ", data " + config.DataDir);
app.Run();
return 0;

// ------------------------------------------------------------------------------------------------

public class PortalConfig
{
    public string DataDir { get; set; } = "/data";
    public string SdkDir { get; set; } = "/sdk";
    public string FeedUrl { get; set; } = "http://packages:8080";
    public string FeedApiKey { get; set; } = "";
    public string AdminPassword { get; set; } = "";
    public string BuildsDir => Path.Combine(DataDir, "builds");
    public string UsersFile => Path.Combine(DataDir, "users.json");

    public static PortalConfig FromEnvironment()
    {
        string Env(string name, string fallback) => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name)) ? fallback : Environment.GetEnvironmentVariable(name)!.Trim();
        var c = new PortalConfig();
        c.DataDir = Env("PORTAL_DATA", c.DataDir);
        c.SdkDir = Env("PORTAL_SDK", c.SdkDir);
        c.FeedUrl = Env("FEED_URL", c.FeedUrl).TrimEnd('/');
        c.FeedApiKey = Env("FEED_API_KEY", "");
        c.AdminPassword = Env("PORTAL_ADMIN_PASSWORD", "");
        return c;
    }
}

/// <summary>Portal users in users.json, passwords as PBKDF2 hashes.</summary>
public static class Users
{
    private static Dictionary<string, string> Load(PortalConfig c) =>
        File.Exists(c.UsersFile) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(c.UsersFile)) ?? new() : new();

    public static void Set(PortalConfig c, string name, string password)
    {
        Directory.CreateDirectory(c.DataDir);
        var users = Load(c);
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 200_000, HashAlgorithmName.SHA256, 32);
        users[name.ToLowerInvariant()] = "pbkdf2$200000$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
        File.WriteAllText(c.UsersFile, JsonSerializer.Serialize(users, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static bool Check(PortalConfig c, string name, string password)
    {
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(password)) return false;
        if (!Load(c).TryGetValue(name.ToLowerInvariant(), out var stored)) return false;
        var parts = stored.Split('$');
        if (parts.Length != 4) return false;
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(parts[2]), int.Parse(parts[1]), HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(hash, Convert.FromBase64String(parts[3]));
    }

    /// <summary>First start: create "admin" from PORTAL_ADMIN_PASSWORD when there are no users yet.</summary>
    public static void Bootstrap(PortalConfig c)
    {
        if (Load(c).Count > 0) return;
        if (string.IsNullOrEmpty(c.AdminPassword)) { Console.WriteLine("No users yet: set PORTAL_ADMIN_PASSWORD or run 'adduser <name> <password>'."); return; }
        Set(c, "admin", c.AdminPassword);
        Console.WriteLine("Created user 'admin'.");
    }
}

public record FeedPackage(string Id, string Version, string Description, List<string> Versions);

/// <summary>The NuGet feed (BaGetter): list packages, versions, download, push.</summary>
public class Feed
{
    private readonly PortalConfig _c;
    private readonly IHttpClientFactory _http;
    public string Error { get; private set; }
    public Feed(PortalConfig c, IHttpClientFactory http) { _c = c; _http = http; }

    private HttpClient Client() { var h = _http.CreateClient(); h.Timeout = TimeSpan.FromSeconds(60); return h; }

    public async Task<List<FeedPackage>> ListPackages()
    {
        try
        {
            using var doc = JsonDocument.Parse(await Client().GetStringAsync(_c.FeedUrl + "/v3/search?take=200&prerelease=false"));
            Error = null;
            var list = new List<FeedPackage>();
            foreach (var p in doc.RootElement.GetProperty("data").EnumerateArray())
            {
                var versions = p.TryGetProperty("versions", out var vs) ? vs.EnumerateArray().Select(v => v.GetProperty("version").GetString()).ToList() : new List<string>();
                list.Add(new FeedPackage(p.GetProperty("id").GetString(), p.GetProperty("version").GetString(),
                    p.TryGetProperty("description", out var d) ? d.GetString() : "", versions));
            }
            return list.OrderBy(p => p.Id).ToList();
        }
        catch (Exception ex) { Error = "Server paket tidak bisa dihubungi (" + _c.FeedUrl + "): " + ex.Message; return new(); }
    }

    public async Task<List<string>> Versions(string id)
    {
        try
        {
            using var doc = JsonDocument.Parse(await Client().GetStringAsync(_c.FeedUrl + "/v3/package/" + id.ToLowerInvariant() + "/index.json"));
            return doc.RootElement.GetProperty("versions").EnumerateArray().Select(v => v.GetString()).ToList();
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound) { return new(); }
        catch (Exception) { return null; }
    }

    public async Task<bool> Download(string id, string version, string target)
    {
        var lower = id.ToLowerInvariant();
        var v = version.ToLowerInvariant();
        var response = await Client().GetAsync(_c.FeedUrl + "/v3/package/" + lower + "/" + v + "/" + lower + "." + v + ".nupkg");
        if (!response.IsSuccessStatusCode) return false;
        await File.WriteAllBytesAsync(target, await response.Content.ReadAsByteArrayAsync());
        return true;
    }

    public async Task Push(string nupkg)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(await File.ReadAllBytesAsync(nupkg)), "package", Path.GetFileName(nupkg));
        using var request = new HttpRequestMessage(HttpMethod.Put, _c.FeedUrl + "/api/v2/package") { Content = content };
        request.Headers.Add("X-NuGet-ApiKey", _c.FeedApiKey);
        var response = await Client().SendAsync(request);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("Server paket menolak publish: " + (int)response.StatusCode + " " + response.ReasonPhrase + " " + await response.Content.ReadAsStringAsync());
    }
}

public class BuildInfo
{
    public string Id { get; set; }
    public string PackageId { get; set; }
    public string Version { get; set; }
    public string PreviousVersion { get; set; }
    public string UploadedBy { get; set; }
    public string Notes { get; set; }
    public DateTime Created { get; set; }
    /// <summary>queued, building, failed, blocked, ready, published</summary>
    public string Status { get; set; }
    public string Message { get; set; }
    public List<string> Activities { get; set; } = new();
    public List<string> Breaking { get; set; } = new();
    public List<string> Added { get; set; } = new();
    public string Sha256 { get; set; }
    /// <summary>"zip" (built here) or "nupkg" (imported, e.g. OpenRPA.UIKit from a release)</summary>
    public string Source { get; set; } = "zip";
    public string PublishedBy { get; set; }
    public DateTime? Published { get; set; }
}

/// <summary>Uploads, builds and their history under DATA/builds/&lt;id&gt;/.</summary>
public class Builds
{
    private static readonly Regex PackageIdRule = new(@"^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+$");
    private static readonly Regex VersionRule = new(@"^\d+\.\d+\.\d+$");
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);
    private readonly PortalConfig _c;
    private readonly Feed _feed;
    public Builds(PortalConfig c, Feed feed) { _c = c; _feed = feed; }

    private string Dir(string id) => Path.Combine(_c.BuildsDir, id);
    private void Save(BuildInfo b) => File.WriteAllText(Path.Combine(Dir(b.Id), "build.json"), JsonSerializer.Serialize(b, new JsonSerializerOptions { WriteIndented = true }));
    private static readonly object LogLock = new();
    private void Append(string id, string line)
    {
        lock (LogLock) File.AppendAllText(Path.Combine(Dir(id), "build.log"), "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + line + "\n");
    }

    public BuildInfo Get(string id)
    {
        if (!Regex.IsMatch(id ?? "", "^[a-z0-9-]+$")) return null;
        var file = Path.Combine(Dir(id), "build.json");
        return File.Exists(file) ? JsonSerializer.Deserialize<BuildInfo>(File.ReadAllText(file)) : null;
    }
    public string Log(string id) { var f = Path.Combine(Dir(id), "build.log"); return File.Exists(f) ? File.ReadAllText(f) : ""; }
    public string NupkgPath(BuildInfo b) => Path.Combine(Dir(b.Id), "out", b.PackageId + "." + b.Version + ".nupkg");
    public string DllPath(BuildInfo b) => Path.Combine(Dir(b.Id), "dll", b.PackageId + ".dll");

    public List<BuildInfo> Recent(int count) =>
        Directory.GetDirectories(_c.BuildsDir).Select(d => Get(Path.GetFileName(d))).Where(b => b != null)
            .OrderByDescending(b => b.Created).Take(count).ToList();

    public async Task<BuildInfo> Start(IFormFile file, string version, string notes, string user)
    {
        var b = new BuildInfo
        {
            Id = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(3)).ToLowerInvariant(),
            Version = version, UploadedBy = user, Notes = notes, Created = DateTime.Now, Status = "queued", PackageId = "?",
        };
        Directory.CreateDirectory(Dir(b.Id));
        await using (var s = File.Create(Path.Combine(Dir(b.Id), "upload.zip"))) await file.CopyToAsync(s);
        Save(b);
        Append(b.Id, "Upload " + file.FileName + " (" + file.Length / 1024 + " KB) oleh " + user);
        _ = Task.Run(() => Run(b));
        return b;
    }

    /// <summary>Import a ready .nupkg (one DLL under lib/net462), e.g. OpenRPA.UIKit from a GitHub release.</summary>
    public async Task<BuildInfo> Import(IFormFile file, string notes, string user)
    {
        var b = new BuildInfo
        {
            Id = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(3)).ToLowerInvariant(),
            UploadedBy = user, Notes = notes, Created = DateTime.Now, Status = "queued", PackageId = "?", Source = "nupkg",
        };
        Directory.CreateDirectory(Dir(b.Id));
        await using (var s = File.Create(Path.Combine(Dir(b.Id), "upload.nupkg"))) await file.CopyToAsync(s);
        Save(b);
        Append(b.Id, "Import " + file.FileName + " (" + file.Length / 1024 + " KB) oleh " + user);
        _ = Task.Run(() => Run(b));
        return b;
    }

    public static (string id, string version) ReadNuspec(string nupkg)
    {
        using var zip = ZipFile.OpenRead(nupkg);
        var entry = zip.Entries.FirstOrDefault(e => !e.FullName.Contains('/') && e.Name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase))
            ?? throw new UserError("Bukan paket NuGet (.nuspec tidak ada)");
        using var stream = entry.Open();
        var doc = System.Xml.Linq.XDocument.Load(stream);
        var meta = doc.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "metadata") ?? throw new UserError("nuspec tanpa metadata");
        string Get(string n) => meta.Elements().FirstOrDefault(e => e.Name.LocalName == n)?.Value?.Trim();
        return (Get("id"), Get("version"));
    }

    private async Task Run(BuildInfo b)
    {
        await OneAtATime.WaitAsync();
        try
        {
            b.Status = "building"; Save(b);
            string pkgDir = null;
            if (b.Source == "nupkg")
            {
                var (nid, nver) = ReadNuspec(Path.Combine(Dir(b.Id), "upload.nupkg"));
                if (string.IsNullOrEmpty(nid) || !PackageIdRule.IsMatch(nid)) throw new UserError("Nama paket '" + nid + "' tidak valid");
                b.PackageId = nid;
                b.Version = nver;
            }
            else
            {
                var src = Path.Combine(Dir(b.Id), "src");
                b.PackageId = Extract(Path.Combine(Dir(b.Id), "upload.zip"), src, b.Id);
                pkgDir = Path.Combine(src, b.PackageId);
            }
            if (b.PackageId.StartsWith(Sets.Prefix, StringComparison.OrdinalIgnoreCase)) throw new UserError("Nama " + Sets.Prefix + "* dipakai untuk set robot");

            var versions = await _feed.Versions(b.PackageId);
            if (versions == null)
            {
                Append(b.Id, "PERINGATAN: server paket (" + _c.FeedUrl + ") tidak bisa dihubungi; versi sebelumnya dan pemeriksaan kompatibilitas dilewati.");
                versions = new List<string>();
            }
            var latest = versions.Where(v => VersionRule.IsMatch(v)).Select(Version.Parse).OrderBy(v => v).LastOrDefault();
            b.PreviousVersion = latest?.ToString(3);
            if (string.IsNullOrEmpty(b.Version))
                b.Version = latest == null ? "1.0.0" : new Version(latest.Major, latest.Minor, latest.Build + 1).ToString(3);
            if (!VersionRule.IsMatch(b.Version)) throw new UserError("Versi '" + b.Version + "' harus seperti 1.0.0");
            if (versions.Contains(b.Version, StringComparer.OrdinalIgnoreCase)) throw new UserError("Versi " + b.Version + " sudah ada di server paket. Pakai versi baru (kosongkan supaya otomatis).");
            if (latest != null && Version.Parse(b.Version) <= latest) throw new UserError("Versi " + b.Version + " harus lebih besar dari versi terakhir " + b.PreviousVersion);
            Save(b);
            Append(b.Id, "Paket " + b.PackageId + " versi " + b.Version + (b.PreviousVersion == null ? " (paket baru)" : " (sebelumnya " + b.PreviousVersion + ")"));

            var outDir = Path.Combine(Dir(b.Id), "out");
            if (b.Source == "nupkg")
            {
                Directory.CreateDirectory(outDir);
                File.Copy(Path.Combine(Dir(b.Id), "upload.nupkg"), NupkgPath(b), true);
                Append(b.Id, "Paket jadi, tidak perlu build");
            }
            else
            {
                var code = await Exec("bash", new[] { Path.Combine(_c.SdkDir, "build.sh"), pkgDir, b.Version, outDir }, b.Id);
                if (code != 0 || !File.Exists(NupkgPath(b))) throw new UserError("Build gagal. Salin log di bawah ke AI untuk diperbaiki, lalu upload zip baru.");
            }

            var dllDir = Path.Combine(Dir(b.Id), "dll");
            Directory.CreateDirectory(dllDir);
            using (var zip = ZipFile.OpenRead(NupkgPath(b)))
            {
                var entry = zip.Entries.FirstOrDefault(e => e.FullName.Equals("lib/net462/" + b.PackageId + ".dll", StringComparison.OrdinalIgnoreCase))
                    ?? throw new UserError("DLL tidak ditemukan di paket");
                entry.ExtractToFile(DllPath(b), true);
            }
            b.Sha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(NupkgPath(b))));

            var surface = Inspector.Read(DllPath(b));
            b.Activities = surface.Activities;
            Append(b.Id, "Activity ditemukan: " + (surface.Activities.Count == 0 ? "(tidak ada)" : string.Join(", ", surface.Activities)));
            if (surface.Activities.Count == 0) throw new UserError("Tidak ada activity di paket ini (class publik turunan CodeActivity/NativeActivity/...)");

            if (b.PreviousVersion != null)
            {
                var prev = Path.Combine(Dir(b.Id), "previous.nupkg");
                if (await _feed.Download(b.PackageId, b.PreviousVersion, prev))
                {
                    using var zip = ZipFile.OpenRead(prev);
                    var entry = zip.Entries.FirstOrDefault(e => e.FullName.Equals("lib/net462/" + b.PackageId + ".dll", StringComparison.OrdinalIgnoreCase));
                    if (entry != null)
                    {
                        var prevDll = Path.Combine(Dir(b.Id), "previous.dll");
                        entry.ExtractToFile(prevDll, true);
                        var before = Inspector.Read(prevDll);
                        b.Breaking = Inspector.Breaking(before, surface);
                        b.Added = surface.Members.Except(before.Members).ToList();
                        Append(b.Id, "Dibanding " + b.PreviousVersion + ": " + b.Added.Count + " properti baru, " + b.Breaking.Count + " perubahan yang merusak workflow lama");
                    }
                }
            }
            if (b.Breaking.Count > 0)
            {
                b.Status = "blocked";
                b.Message = "Versi ini menghapus atau mengubah properti versi " + b.PreviousVersion + ". Workflow lama akan rusak. Minta AI mengembalikannya (boleh menambah, tidak boleh menghapus/mengganti).";
            }
            else
            {
                b.Status = "ready";
                b.Message = (b.Source == "nupkg" ? "Paket valid." : "Build berhasil.") + " Unduh DLL untuk dites di OpenRPA, lalu Publish.";
            }
            Append(b.Id, b.Message);
        }
        catch (UserError ex) { b.Status = "failed"; b.Message = ex.Message; Append(b.Id, "GAGAL: " + ex.Message); }
        catch (Exception ex) { b.Status = "failed"; b.Message = "Kesalahan portal: " + ex.Message; Append(b.Id, ex.ToString()); }
        finally { Save(b); OneAtATime.Release(); }
    }

    /// <summary>Takes only *.cs and README.md from the zip; the zip must hold one folder named like the package.</summary>
    private string Extract(string zipPath, string target, string id)
    {
        Directory.CreateDirectory(target);
        string packageId = null;
        int files = 0;
        long total = 0;
        using var zip = ZipFile.OpenRead(zipPath);
        foreach (var entry in zip.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            var parts = entry.FullName.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Any(p => p == ".." || p.StartsWith("."))) continue;
            if (parts.Length < 2) throw new UserError("Zip harus berisi SATU folder bernama seperti Company.Activities.Nama, berisi file .cs (ditemukan file '" + entry.FullName + "' di luar folder)");
            if (packageId == null) packageId = parts[0];
            else if (!string.Equals(packageId, parts[0], StringComparison.Ordinal)) throw new UserError("Zip berisi lebih dari satu folder (" + packageId + ", " + parts[0] + "). Satu zip = satu paket.");
            var isCs = entry.Name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
            var isReadme = parts.Length == 2 && entry.Name.Equals("README.md", StringComparison.OrdinalIgnoreCase);
            if (!isCs && !isReadme) { Append(id, "Diabaikan: " + entry.FullName); continue; }
            if (++files > 300) throw new UserError("Terlalu banyak file (maks 300 .cs)");
            total += entry.Length;
            if (total > 10 * 1024 * 1024) throw new UserError("Isi zip terlalu besar (maks 10 MB)");
            var dest = Path.GetFullPath(Path.Combine(target, Path.Combine(parts)));
            if (!dest.StartsWith(Path.GetFullPath(target) + Path.DirectorySeparatorChar)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            entry.ExtractToFile(dest, true);
        }
        if (packageId == null) throw new UserError("Zip kosong");
        if (!PackageIdRule.IsMatch(packageId)) throw new UserError("Nama folder '" + packageId + "' harus seperti Company.Activities.Nama");
        if (files == 0) throw new UserError("Tidak ada file .cs di folder " + packageId);
        Append(id, files + " file diambil dari folder " + packageId);
        return packageId;
    }

    private async Task<int> Exec(string exe, string[] arguments, string id)
    {
        var psi = new ProcessStartInfo(exe) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in arguments) psi.ArgumentList.Add(a);
        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        psi.Environment["DOTNET_NOLOGO"] = "1";
        psi.Environment["SDK_LIB"] = Path.Combine(_c.SdkDir, "lib");
        using var p = Process.Start(psi)!;
        p.OutputDataReceived += (_, e) => { if (e.Data != null) Append(id, e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) Append(id, e.Data); };
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try { await p.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException) { try { p.Kill(true); } catch { } Append(id, "Build dihentikan: lebih dari 5 menit"); return -1; }
        return p.ExitCode;
    }

    public async Task Publish(BuildInfo b, string user)
    {
        if (b.Status != "ready") return;
        try
        {
            await _feed.Push(NupkgPath(b));
            b.Status = "published"; b.PublishedBy = user; b.Published = DateTime.Now;
            b.Message = "Dipublish ke server paket oleh " + user + ".";
            Append(b.Id, b.Message);
        }
        catch (Exception ex) { b.Message = ex.Message; Append(b.Id, "Publish gagal: " + ex.Message); }
        Save(b);
    }
}

public class UserError : Exception { public UserError(string m) : base(m) { } }

public static class Html
{
    private static string E(string s) => WebUtility.HtmlEncode(s ?? "");

    public static IResult Page(string title, string body) => Results.Text(PageText(title, body), "text/html; charset=utf-8");
    public static string PageText(string title, string body) => $@"<!DOCTYPE html><html lang=""id""><head><meta charset=""utf-8""><meta name=""viewport"" content=""width=device-width,initial-scale=1"">
<title>{E(title)} - RPA Package Portal</title><style>
:root{{--navy:#0F1E36;--teal:#0F9D8A;--orange:#F28C28;--bg:#F7F5F0;--line:#DDE2E8;--muted:#5A6570}}
*{{box-sizing:border-box}}body{{margin:0;font:15px/1.5 'Segoe UI',system-ui,sans-serif;background:var(--bg);color:var(--navy)}}
header{{background:var(--navy);color:#fff;padding:14px 24px;display:flex;justify-content:space-between;align-items:center;gap:12px;flex-wrap:wrap}}
header a{{color:#fff;text-decoration:none;font-weight:600;font-size:18px}}main{{max-width:1100px;margin:0 auto;padding:24px}}
.card{{background:#fff;border:1px solid var(--line);border-radius:8px;padding:18px 20px;margin-bottom:18px}}
h1{{font-size:24px;margin:0 0 12px}}h2{{font-size:18px;margin:0 0 10px}}table{{width:100%;border-collapse:collapse}}
td,th{{text-align:left;padding:7px 8px;border-bottom:1px solid var(--line);vertical-align:top}}th{{color:var(--muted);font-weight:600;font-size:13px}}
.pill{{display:inline-block;padding:1px 10px;border-radius:10px;font-size:13px;font-weight:600;color:#fff}}
.ready,.published{{background:var(--teal)}}.failed,.blocked{{background:#C0392B}}.building,.queued{{background:var(--orange)}}
button,.btn{{background:var(--teal);color:#fff;border:0;border-radius:6px;padding:9px 16px;font:600 15px 'Segoe UI',sans-serif;cursor:pointer;text-decoration:none;display:inline-block}}
.btn.secondary{{background:#fff;color:var(--navy);border:1px solid var(--line)}}input[type=text],input[type=password]{{padding:8px;border:1px solid var(--line);border-radius:6px;font-size:15px;width:100%}}
pre{{background:#0F1E36;color:#E6EEF5;padding:12px;border-radius:6px;overflow:auto;max-height:420px;font-size:12.5px;white-space:pre-wrap}}
.muted{{color:var(--muted)}}.row{{display:flex;gap:12px;flex-wrap:wrap;align-items:end}}.row>*{{flex:1;min-width:180px}}
ul{{margin:6px 0;padding-left:20px}}.warn{{border-left:4px solid #C0392B}}.ok{{border-left:4px solid var(--teal)}}
</style></head><body><header><span><a href=""/"">RPA Package Portal</a> &nbsp; <a href=""/"" style=""font-size:14px;font-weight:400"">Paket</a> &nbsp; <a href=""/sets"" style=""font-size:14px;font-weight:400"">Set robot</a></span>
<form method=""post"" action=""/logout"" style=""margin:0""><button class=""btn secondary"" style=""padding:4px 12px"">Keluar</button></form></header><main>{body}</main></body></html>";

    public static string LoginForm(bool failed) => $@"<div class=""card"" style=""max-width:380px;margin:40px auto""><h1>Masuk</h1>
{(failed ? @"<p style=""color:#C0392B"">Nama atau password salah.</p>" : "")}
<form method=""post"" action=""/login""><p>Nama<br><input type=""text"" name=""name"" autofocus></p><p>Password<br><input type=""password"" name=""password""></p><button>Masuk</button></form></div>";

    public static string Error(string message) => $@"<div class=""card warn""><p>{E(message)}</p><a class=""btn secondary"" href=""/"">Kembali</a></div>";

    public static string Home(string user, List<FeedPackage> packages, List<BuildInfo> recent, string feedError)
    {
        var sb = new StringBuilder();
        sb.Append($@"<div class=""card""><h1>Upload paket activity</h1>
<p class=""muted"">Zip dari AI: <b>satu folder</b> bernama seperti <code>Company.Activities.Http</code> berisi file <code>.cs</code>. Portal membuild, memeriksa, lalu kamu bisa mengunduh DLL untuk tes dan mem-publish.</p>
<form method=""post"" action=""/upload"" enctype=""multipart/form-data""><div class=""row"">
<div><input type=""file"" name=""zip"" accept="".zip"" required></div>
<div><input type=""text"" name=""version"" placeholder=""Versi (kosong = otomatis)""></div>
<div style=""flex:2""><input type=""text"" name=""notes"" placeholder=""Catatan, mis. tambah opsi Retry""></div>
<div style=""flex:0""><button>Upload &amp; build</button></div></div></form>
<details style=""margin-top:12px""><summary class=""muted"">Import paket jadi (.nupkg), mis. OpenRPA.UIKit dari release</summary>
<form method=""post"" action=""/import"" enctype=""multipart/form-data"" style=""margin-top:8px""><div class=""row"">
<div><input type=""file"" name=""nupkg"" accept="".nupkg"" required></div>
<div style=""flex:2""><input type=""text"" name=""notes"" placeholder=""Catatan""></div>
<div style=""flex:0""><button>Import</button></div></div></form></details></div>");

        sb.Append(@"<div class=""card""><h2>Paket di server</h2>");
        if (feedError != null) sb.Append($@"<p style=""color:#C0392B"">{E(feedError)}</p>");
        if (packages.Count == 0) sb.Append(@"<p class=""muted"">Belum ada paket.</p>");
        else
        {
            sb.Append("<table><tr><th>Paket</th><th>Versi terbaru</th><th>Semua versi</th></tr>");
            foreach (var p in packages.Where(p => !p.Id.StartsWith(Sets.Prefix, StringComparison.OrdinalIgnoreCase)))
                sb.Append($"<tr><td><b>{E(p.Id)}</b><br><span class=\"muted\">{E(p.Description)}</span></td><td>{E(p.Version)}</td><td class=\"muted\">{E(string.Join(", ", Enumerable.Reverse(p.Versions)))}</td></tr>");
            sb.Append("</table>");
        }
        sb.Append("</div>");

        sb.Append(@"<div class=""card""><h2>Build terakhir</h2>");
        if (recent.Count == 0) sb.Append(@"<p class=""muted"">Belum ada build.</p>");
        else
        {
            sb.Append("<table><tr><th>Waktu</th><th>Paket</th><th>Versi</th><th>Oleh</th><th>Status</th></tr>");
            foreach (var b in recent)
                sb.Append($"<tr><td>{b.Created:dd MMM HH:mm}</td><td><a href=\"/builds/{E(b.Id)}\">{E(b.PackageId)}</a></td><td>{E(b.Version)}</td><td>{E(b.UploadedBy)}</td><td><span class=\"pill {E(b.Status)}\">{E(Label(b.Status))}</span></td></tr>");
            sb.Append("</table>");
        }
        sb.Append("</div>");
        return sb.ToString();
    }

    public static string SetsPage(Dictionary<string, List<SetVersion>> data, string feedError)
    {
        var sb = new StringBuilder();
        sb.Append(@"<div class=""card""><h1>Set robot</h1><p class=""muted"">Robot dan PC mengikuti satu set: <b>pilot</b> (beberapa PC uji) atau <b>stable</b> (semua). Paket dari halaman build masuk ke pilot; setelah aman, promote ke stable. Setiap perubahan membuat versi set baru, jadi bisa di-rollback.</p>");
        if (feedError != null) sb.Append($@"<p style=""color:#C0392B"">{E(feedError)}</p>");
        sb.Append(@"<form method=""post"" action=""/sets/promote"" onsubmit=""return confirm('Semua robot stable akan memakai isi pilot sekarang. Lanjut?')""><button>Promote pilot → stable</button></form></div>");
        foreach (var kv in data)
        {
            var current = kv.Value.FirstOrDefault();
            sb.Append($@"<div class=""card""><h2>{E(kv.Key)} <span class=""muted"" style=""font-weight:400"">{E(Sets.IdOf(kv.Key))} {E(current?.Version ?? "(belum ada)")}</span></h2>");
            if (current == null) { sb.Append(@"<p class=""muted"">Belum ada.</p></div>"); continue; }
            sb.Append("<table><tr><th>Paket</th><th>Versi</th><th></th></tr>");
            foreach (var p in current.Packages)
            {
                var remove = kv.Key == "pilot"
                    ? $@"<form method=""post"" action=""/sets/pilot/remove"" style=""margin:0""><input type=""hidden"" name=""id"" value=""{E(p.Id)}""><button class=""btn secondary"" style=""padding:3px 10px"">Keluarkan</button></form>" : "";
                sb.Append($"<tr><td><b>{E(p.Id)}</b></td><td>{E(p.Version)}</td><td>{remove}</td></tr>");
            }
            sb.Append("</table><h2 style=\"margin-top:16px\">Riwayat</h2><table><tr><th>Versi set</th><th>Catatan</th><th>Oleh</th><th>Isi</th><th></th></tr>");
            foreach (var v in kv.Value)
            {
                var rollback = v == current ? "<span class=\"muted\">aktif</span>"
                    : $@"<form method=""post"" action=""/sets/{E(kv.Key)}/rollback"" style=""margin:0"" onsubmit=""return confirm('Kembalikan {E(kv.Key)} ke isi versi {E(v.Version)}?')""><input type=""hidden"" name=""version"" value=""{E(v.Version)}""><button class=""btn secondary"" style=""padding:3px 10px"">Rollback ke sini</button></form>";
                sb.Append($"<tr><td>{E(v.Version)}</td><td>{E(v.Note)}</td><td>{E(v.By)}</td><td class=\"muted\">{E(string.Join(", ", v.Packages.Select(p => p.Id + " " + p.Version)))}</td><td>{rollback}</td></tr>");
            }
            sb.Append("</table></div>");
        }
        return sb.ToString();
    }

    public static string Label(string status) => status switch
    {
        "queued" => "antre", "building" => "sedang build", "failed" => "gagal", "blocked" => "ditahan",
        "ready" => "siap publish", "published" => "dipublish", _ => status,
    };

    public static string Build(BuildInfo b, string log)
    {
        var sb = new StringBuilder();
        var running = b.Status is "queued" or "building";
        if (running) sb.Append(@"<meta http-equiv=""refresh"" content=""3"">");
        var cls = b.Status is "ready" or "published" ? "ok" : b.Status is "failed" or "blocked" ? "warn" : "";
        sb.Append($@"<div class=""card {cls}""><h1>{E(b.PackageId)} {E(b.Version)} <span class=""pill {E(b.Status)}"">{E(Label(b.Status))}</span></h1>
<p>{E(b.Message ?? (running ? "Sedang diproses..." : ""))}</p>
<p class=""muted"">Diupload {b.Created:dd MMM yyyy HH:mm} oleh {E(b.UploadedBy)}{(string.IsNullOrEmpty(b.Notes) ? "" : " · " + E(b.Notes))}{(b.PreviousVersion != null ? " · versi sebelumnya " + E(b.PreviousVersion) : "")}</p>");
        if (b.Status is "ready" or "published" or "blocked")
            sb.Append($@"<p><a class=""btn secondary"" href=""/builds/{E(b.Id)}/dll"">Unduh DLL untuk tes</a> <a class=""btn secondary"" href=""/builds/{E(b.Id)}/nupkg"">Unduh .nupkg</a></p>
<p class=""muted"">Tes: tutup OpenRPA, salin DLL ke <code>Documents\OpenRPA\extensions</code>, buka OpenRPA lagi.</p>");
        if (b.Status == "ready")
            sb.Append($@"<form method=""post"" action=""/builds/{E(b.Id)}/publish""><button>Publish ke server paket</button></form>");
        if (b.Status == "published")
            sb.Append($@"<form method=""post"" action=""/builds/{E(b.Id)}/pilot""><button>Masukkan ke set pilot</button> <span class=""muted"">Robot pilot memasangnya di cek update berikutnya. Setelah aman: Set robot → Promote ke stable.</span></form>");
        sb.Append("</div>");

        if (b.Activities.Count > 0)
            sb.Append("<div class=\"card\"><h2>Activity di paket ini</h2><ul>" + string.Concat(b.Activities.Select(a => "<li>" + E(a) + "</li>")) + "</ul></div>");
        if (b.Breaking.Count > 0)
            sb.Append("<div class=\"card warn\"><h2>Merusak workflow lama</h2><ul>" + string.Concat(b.Breaking.Select(a => "<li>" + E(a) + "</li>")) + "</ul></div>");
        if (b.Added.Count > 0)
            sb.Append("<div class=\"card\"><h2>Properti baru</h2><ul>" + string.Concat(b.Added.Select(a => "<li>" + E(a) + "</li>")) + "</ul></div>");
        sb.Append($@"<div class=""card""><h2>Log build</h2><pre>{E(log)}</pre></div>");
        return sb.ToString();
    }
}
