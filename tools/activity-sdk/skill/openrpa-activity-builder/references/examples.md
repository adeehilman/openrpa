# Examples (these exact files build in CI)

The SDK's `samples/` folder holds working packages; copy their patterns.

## 1. Simple activity (AutoDesigner) — `Company.Activities.Http/HttpRequest.cs`

```csharp
[DisplayName("HTTP Request")]
[Description("Sends an HTTP request and returns the status code and response body.")]
[Designer(typeof(OpenRPA.UIKit.Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
public class HttpRequest : CodeActivity
{
    public HttpRequest() { Method = new InArgument<string>("GET"); Timeout = new InArgument<TimeSpan>(TimeSpan.FromSeconds(30)); }

    [RequiredArgument, Category("Input"), DisplayName("URL")] public InArgument<string> Url { get; set; }
    [Category("Input")] public InArgument<string> Method { get; set; }
    [Category("Input")] public InArgument<string> Body { get; set; }
    [Category("Options")] public InArgument<TimeSpan> Timeout { get; set; }
    [Category("Output"), DisplayName("Status code")] public OutArgument<int> StatusCode { get; set; }
    [Category("Output"), DisplayName("Response")] public OutArgument<string> ResponseBody { get; set; }

    protected override void Execute(CodeActivityContext context)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        using (var client = new HttpClient { Timeout = Timeout.Get(context) })
        using (var request = new HttpRequestMessage(new HttpMethod(Method.Get(context) ?? "GET"), Url.Get(context)))
        {
            var body = Body.Get(context);
            if (body != null && request.Method != HttpMethod.Get) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            using (var response = client.SendAsync(request).GetAwaiter().GetResult())
            {
                StatusCode.Set(context, (int)response.StatusCode);
                ResponseBody.Set(context, response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
            }
        }
    }
}
```

## 2. Screen element (Indicate on screen) — `Company.Activities.Samples/GetAttribute.cs`

```csharp
using OpenRPA; using OpenRPA.Interfaces; using OpenRPA.UIKit;

[DisplayName("Get Attribute")]
[Designer(typeof(OpenRPA.UIKit.Designers.TargetDesigner), typeof(System.ComponentModel.Design.IDesigner))]
public class GetAttribute : UIKitTargetActivity
{
    public GetAttribute() { DisplayName = "Get Attribute"; Attribute = new InArgument<string>("Name"); }
    [Category("Input")] public InArgument<string> Attribute { get; set; }
    [Category("Output")] public OutArgument<string> Result { get; set; }

    protected override void Run(NativeActivityContext context, ResolveResult target, UIKitAppScope scope)
    {
        var e = target.Element;
        var value = (Attribute.Get(context) ?? "Name").ToLowerInvariant() == "value"
            ? new UIElement(e).Value : e.Properties.Name.ValueOrDefault;
        Result.Set(context, value ?? "");
    }
}
```

## 3. SAP (uses the enclosing SAP Logon session) — `Company.Activities.Samples/SapStatusBar.cs`

```csharp
using OpenRPA.UIKit; using OpenRPA.UIKit.Sap;

[DisplayName("SAP Get Status Bar")]
[Designer(typeof(OpenRPA.UIKit.Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
public class SapStatusBar : NativeActivity
{
    [Category("Input"), DisplayName("Session id")] public InArgument<string> SessionId { get; set; }
    [Category("Output"), DisplayName("Message type")] public OutArgument<string> MessageType { get; set; }
    [Category("Output")] public OutArgument<string> Text { get; set; }

    protected override void Execute(NativeActivityContext context)
    {
        dynamic engine = SapGui.GetEngine(TimeSpan.FromSeconds(5));
        dynamic session = SapGui.SessionFor(engine, SessionId.Get(context), UIKitAppScope.From(context));
        string text;
        string type = SapGui.Status(session, out text);
        MessageType.Set(context, type);
        Text.Set(context, text);
    }
}
```

## Compatible change (version 1.0.1 of HttpRequest)

Allowed: add `[Category("Options")] public InArgument<int> Retry { get; set; }` with default 0 = old behaviour.
Not allowed: removing `Timeout`, renaming `Url` to `Endpoint`, changing `StatusCode` to `OutArgument<string>`.
