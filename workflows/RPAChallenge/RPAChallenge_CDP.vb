' RPA Challenge over the Chrome DevTools Protocol (no browser extension needed).
' Works with Chrome, Edge and Lightpanda: all three serve CDP on a debugging port.
Dim cdpBase As String = If(String.IsNullOrEmpty(cdp), "http://127.0.0.1:9222", cdp.TrimEnd("/"c))
Dim exe As String = If(String.IsNullOrEmpty(browser), "chrome", browser.Trim().ToLower())
If exe = "edge" Then exe = "msedge"
' browserpath: full path to a portable browser, e.g. chrome-headless-shell.exe from the zip.
Dim exePath As String = If(String.IsNullOrEmpty(browserpath), exe & ".exe", Environment.ExpandEnvironmentVariables(browserpath.Trim().Trim(""""c)))
If Not String.IsNullOrEmpty(browserpath) AndAlso Not System.IO.File.Exists(exePath) Then Throw New Exception("browserpath not found: " & exePath)
Dim http As New System.Net.WebClient()
http.Proxy = Nothing
http.Encoding = System.Text.Encoding.UTF8

Dim wsUrl As String = Nothing
Dim getWsUrl As Func(Of String) = Function()
        Try
            Return Newtonsoft.Json.Linq.JObject.Parse(http.DownloadString(cdpBase & "/json/version")).Value(Of String)("webSocketDebuggerUrl")
        Catch ex As Exception
            Return Nothing
        End Try
    End Function
wsUrl = getWsUrl()
If wsUrl Is Nothing Then
    If exe = "lightpanda" AndAlso String.IsNullOrEmpty(browserpath) Then Throw New Exception("Lightpanda is not answering at " & cdpBase & ". Start it first: lightpanda serve --host 127.0.0.1 --port 9222")
    Dim debugPort As String = New Uri(cdpBase).Port.ToString()
    Dim profileDir As String = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "openrpa-cdp-" & System.IO.Path.GetFileNameWithoutExtension(exePath))
    System.Diagnostics.Process.Start(exePath, "--remote-debugging-port=" & debugPort & " --user-data-dir=""" & profileDir & """ --no-first-run --no-default-browser-check about:blank")
    For i As Integer = 1 To 40
        System.Threading.Thread.Sleep(500)
        wsUrl = getWsUrl()
        If wsUrl IsNot Nothing Then Exit For
    Next
    If wsUrl Is Nothing Then Throw New Exception(exePath & " did not open its debugging port " & debugPort & ". A Group Policy (RemoteDebuggingAllowed) may block it; try browser = msedge or lightpanda.")
End If
' Lightpanda reports a ws url with its own host name; keep the host we connected to.
Dim wsUri As New Uri(wsUrl)
Dim baseUri As New Uri(cdpBase)
wsUrl = "ws://" & baseUri.Host & ":" & baseUri.Port.ToString() & wsUri.PathAndQuery

Dim ws As New System.Net.WebSockets.ClientWebSocket()
ws.ConnectAsync(New Uri(wsUrl), System.Threading.CancellationToken.None).Wait()
Dim msgId As Integer = 0
Dim sessionId As String = Nothing
Dim send As Func(Of String, Newtonsoft.Json.Linq.JObject, Newtonsoft.Json.Linq.JToken) = Function(method As String, params As Newtonsoft.Json.Linq.JObject)
        msgId += 1
        Dim myId As Integer = msgId
        Dim req As New Newtonsoft.Json.Linq.JObject()
        req("id") = myId
        req("method") = method
        req("params") = If(params, New Newtonsoft.Json.Linq.JObject())
        If sessionId IsNot Nothing Then req("sessionId") = sessionId
        Dim outBytes As Byte() = System.Text.Encoding.UTF8.GetBytes(req.ToString(Newtonsoft.Json.Formatting.None))
        ws.SendAsync(New ArraySegment(Of Byte)(outBytes), System.Net.WebSockets.WebSocketMessageType.Text, True, System.Threading.CancellationToken.None).Wait()
        Dim buffer(65535) As Byte
        Do
            Dim ms As New System.IO.MemoryStream()
            Dim res As System.Net.WebSockets.WebSocketReceiveResult = Nothing
            Do
                Dim task As System.Threading.Tasks.Task(Of System.Net.WebSockets.WebSocketReceiveResult) = ws.ReceiveAsync(New ArraySegment(Of Byte)(buffer), System.Threading.CancellationToken.None)
                If Not task.Wait(30000) Then Throw New TimeoutException("No answer from the browser to " & method)
                res = task.Result
                ms.Write(buffer, 0, res.Count)
            Loop Until res.EndOfMessage
            Dim answer As Newtonsoft.Json.Linq.JObject = Newtonsoft.Json.Linq.JObject.Parse(System.Text.Encoding.UTF8.GetString(ms.ToArray()))
            If answer("id") IsNot Nothing AndAlso answer("id").ToObject(Of Integer)() = myId Then
                If answer("error") IsNot Nothing Then Throw New Exception(method & " failed: " & answer("error").ToString())
                Return answer("result")
            End If
        Loop
    End Function
Dim evalJs As Func(Of String, Newtonsoft.Json.Linq.JToken) = Function(js As String)
        Dim p As New Newtonsoft.Json.Linq.JObject()
        p("expression") = js
        p("returnByValue") = True
        Dim r As Newtonsoft.Json.Linq.JToken = send("Runtime.evaluate", p)
        If r("exceptionDetails") IsNot Nothing Then Throw New Exception("JavaScript error: " & r("exceptionDetails").ToString())
        Return r("result")("value")
    End Function
Dim isTrue As Func(Of Newtonsoft.Json.Linq.JToken, Boolean) = Function(t As Newtonsoft.Json.Linq.JToken) t IsNot Nothing AndAlso t.Type = Newtonsoft.Json.Linq.JTokenType.Boolean AndAlso t.ToObject(Of Boolean)()

Try
    ' New tab with the challenge, then attach to it (flat session).
    Dim tp As New Newtonsoft.Json.Linq.JObject()
    tp("url") = "about:blank"
    Dim targetId As String = send("Target.createTarget", tp).Value(Of String)("targetId")
    Dim ap As New Newtonsoft.Json.Linq.JObject()
    ap("targetId") = targetId
    ap("flatten") = True
    Dim newSession As String = send("Target.attachToTarget", ap).Value(Of String)("sessionId")
    sessionId = newSession
    Dim np As New Newtonsoft.Json.Linq.JObject()
    np("url") = site
    send.Invoke("Page.navigate", np)

    Dim ready As Boolean = False
    For i As Integer = 1 To 60
        System.Threading.Thread.Sleep(500)
        Try
            If isTrue(evalJs("document.readyState === 'complete' && Array.prototype.some.call(document.querySelectorAll('button'), function(b){ return (b.textContent || '').trim().toLowerCase() === 'start'; })")) Then
                ready = True
                Exit For
            End If
        Catch ex As Exception
            ' page still loading
        End Try
    Next
    If Not ready Then Throw New Exception("The challenge page did not load (no Start button after 30 s): " & site)
    If Not isTrue(evalJs("(function(){ var b = Array.prototype.filter.call(document.querySelectorAll('button'), function(x){ return (x.textContent || '').trim().toLowerCase() === 'start'; }); if (b.length) { b[0].click(); return true; } return false; })()")) Then Throw New Exception("Start button not found")
    System.Threading.Thread.Sleep(300)

    rounds = 0
    For Each dataRow As System.Data.DataRow In dt.Rows
        If dataRow.IsNull(0) OrElse String.IsNullOrWhiteSpace(dataRow(0).ToString()) Then Continue For
        Dim values As New Newtonsoft.Json.Linq.JObject()
        For Each col As System.Data.DataColumn In dt.Columns
            Dim key As New System.Text.StringBuilder()
            For Each ch As Char In col.ColumnName.ToLower()
                If Char.IsLetter(ch) Then key.Append(ch)
            Next
            values(key.ToString()) = dataRow(col).ToString().Trim()
        Next
        Dim filledCount As Newtonsoft.Json.Linq.JToken = evalJs("(function(d){ d.role = d.roleincompany; d.phone = d.phonenumber; var n = 0; var inputs = document.querySelectorAll('form input'); for (var i = 0; i < inputs.length; i++) { var el = inputs[i]; if (el.type === 'submit') continue; var lab = el.parentElement ? el.parentElement.textContent : ''; var key = (lab || '').toLowerCase().replace(/[^a-z]/g, ''); var alt = (el.getAttribute('ng-reflect-name') || '').toLowerCase().replace(/^label/, ''); var v = d[key]; if (v === undefined) { v = d[alt]; } if (v !== undefined) { el.value = v; el.dispatchEvent(new Event('input', { bubbles: true })); n++; } } var btn = document.querySelector('input[type=submit]'); if (btn) { btn.click(); } return n; })" & "(" & values.ToString(Newtonsoft.Json.Formatting.None) & ")")
        If filledCount Is Nothing OrElse filledCount.ToObject(Of Integer)() < 7 Then
            Throw New Exception("Round " & (rounds + 1).ToString() & ": only " & If(filledCount Is Nothing, "0", filledCount.ToString()) & " of 7 fields filled")
        End If
        rounds += 1
        System.Threading.Thread.Sleep(200)
    Next
    System.Threading.Thread.Sleep(1000)
    Dim resultText As Newtonsoft.Json.Linq.JToken = evalJs("(function(){ var m = document.querySelector('.message2') || document.querySelector('.congratulations'); return (m && m.textContent.trim()) ? m.textContent.trim() : document.body.textContent.replace(/\s+/g, ' ').substring(0, 400); })()")
    message = If(resultText Is Nothing, "", resultText.ToString())
Finally
    Try
        ws.CloseAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "done", System.Threading.CancellationToken.None).Wait(2000)
    Catch ex As Exception
    End Try
    ws.Dispose()
End Try
