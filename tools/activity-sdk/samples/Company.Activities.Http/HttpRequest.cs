using System;
using System.Activities;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using OpenRPA.Interfaces;

namespace Company.Activities.Http
{
    /// <summary>
    /// Like UiPath's HTTP Request: sends a request and returns status code, body and headers.
    /// Example activity package for the Activity SDK: only .cs, the designer comes from UIKit's AutoDesigner.
    /// </summary>
    [DisplayName("HTTP Request")]
    [Description("Sends an HTTP request (GET, POST, PUT, PATCH, DELETE) and returns the status code and response body.")]
    [Designer(typeof(OpenRPA.UIKit.Designers.AutoDesigner), typeof(System.ComponentModel.Design.IDesigner))]
    public class HttpRequest : CodeActivity
    {
        public HttpRequest()
        {
            Method = new InArgument<string>("GET");
            ContentType = new InArgument<string>("application/json");
            Timeout = new InArgument<TimeSpan>(TimeSpan.FromSeconds(30));
        }

        [RequiredArgument]
        [Category("Input")]
        [DisplayName("URL")]
        [Description("Full address, e.g. \"https://api.example.com/orders/123\".")]
        public InArgument<string> Url { get; set; }

        [Category("Input")]
        [Description("GET, POST, PUT, PATCH or DELETE.")]
        public InArgument<string> Method { get; set; }

        [Category("Input")]
        [Description("Request body, e.g. a JSON string. Ignored for GET.")]
        public InArgument<string> Body { get; set; }

        [Category("Options")]
        [DisplayName("Content type")]
        public InArgument<string> ContentType { get; set; }

        [Category("Options")]
        [Description("Extra headers, e.g. New Dictionary(Of String, String) From {{\"Authorization\", \"Bearer \" + token}}.")]
        public InArgument<Dictionary<string, string>> Headers { get; set; }

        [Category("Options")]
        public InArgument<TimeSpan> Timeout { get; set; }

        [Category("Options")]
        [DisplayName("Fail on error status")]
        [Description("Throw when the status code is 400 or higher. Off: just return the status code.")]
        public bool FailOnErrorStatus { get; set; }

        [Category("Output")]
        [DisplayName("Status code")]
        public OutArgument<int> StatusCode { get; set; }

        [Category("Output")]
        [DisplayName("Response")]
        public OutArgument<string> ResponseBody { get; set; }

        [Category("Output")]
        [DisplayName("Response headers")]
        public OutArgument<Dictionary<string, string>> ResponseHeaders { get; set; }

        protected override void Execute(CodeActivityContext context)
        {
            var url = Url.Get(context);
            var method = (Method.Get(context) ?? "GET").Trim().ToUpperInvariant();
            var body = Body.Get(context);
            var contentType = ContentType.Get(context) ?? "application/json";
            var headers = Headers.Get(context);
            var timeout = Timeout.Get(context);

            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var client = new HttpClient { Timeout = timeout > TimeSpan.Zero ? timeout : TimeSpan.FromSeconds(30) })
            using (var request = new HttpRequestMessage(new HttpMethod(method), url))
            {
                if (headers != null)
                {
                    foreach (var h in headers)
                    {
                        if (!request.Headers.TryAddWithoutValidation(h.Key, h.Value))
                            Log.Debug("HTTP Request: header " + h.Key + " is a content header, set with Content type");
                    }
                }
                if (method != "GET" && method != "HEAD" && body != null)
                    request.Content = new StringContent(body, Encoding.UTF8, contentType);

                Log.Debug("HTTP Request: " + method + " " + url);
                using (var response = client.SendAsync(request).GetAwaiter().GetResult())
                {
                    var text = response.Content == null ? "" : response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    var code = (int)response.StatusCode;
                    var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var h in response.Headers) all[h.Key] = string.Join(", ", h.Value);
                    if (response.Content != null) foreach (var h in response.Content.Headers) all[h.Key] = string.Join(", ", h.Value);

                    StatusCode.Set(context, code);
                    ResponseBody.Set(context, text);
                    ResponseHeaders.Set(context, all);
                    Log.Debug("HTTP Request: " + code + " " + response.ReasonPhrase + ", " + text.Length + " characters");
                    if (FailOnErrorStatus && code >= 400)
                        throw new InvalidOperationException("HTTP Request: " + method + " " + url + " returned " + code + " " + response.ReasonPhrase);
                }
            }
        }
    }
}
