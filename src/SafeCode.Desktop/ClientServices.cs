using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using SafeCode.Core;

namespace SafeCode.Desktop;

internal sealed class UsagePreferences
{
    public bool Enabled {get;set;}
    public bool DiagnosticsEnabled {get;set;}
    public int OptInVersion {get;set;}
    public int DiagnosticScopeVersion {get;set;}
    public bool Confirmed {get;set;}
    public int DiagnosticNoticeVersion {get;set;}
    public string InstallationId {get;set;}="";
    public string DiagnosticInstallationId {get;set;}="";
}
internal sealed record DiagnosticContext(string InstallationId,string SessionId,string OperationId);
internal sealed record FeedbackContext(DiagnosticContext Correlation,DiagnosticReport Report);
internal sealed record DownloadedInstaller(string Path,string Digest);
internal sealed record UpdateInfo(string CurrentVersion,string? Version,string Status,string? Page,bool CanInstall=false);
internal sealed class ClientServices : IDisposable
{
    private const string Repository="allwaysonline114/Everlong";
    private const string UpstreamRepository="Muchuaner/safe-code";
    private const string UpstreamReleasesPage="https://github.com/"+UpstreamRepository+"/releases";
    private const string UpstreamReleasesAtom=UpstreamReleasesPage+".atom";
    private const string UpstreamReleaseTagPrefix=UpstreamReleasesPage+"/tag/";
    private const string UpstreamReleasesFeedId="tag:github.com,2008:"+UpstreamReleasesPage;
    private const string AtomNamespace="http://www.w3.org/2005/Atom";
    private const string UpToDateStatus="当前已同步至开源上游最新基线";
    private const string OfflineProbeStatus="暂未连接到开源上游版本源，可稍后重试";
    private const int ExplicitOptInVersion=1;
    private const int CurrentDiagnosticScope=2;
    private readonly string preferencesPath;
    private readonly string currentVersion;
    private readonly HttpClient http;
    private UsagePreferences preferences;
    private int diagnosticGeneration;
    private readonly object diagnosticGate=new();
    private bool disposed;
    private DateTimeOffset lastCheck;
    private DateTimeOffset apiBlockedUntil;
    private UpdateInfo? lastUpdate;
    private bool lastUpdateFromFallback;
    private readonly SemaphoreSlim updateCheckGate=new(1,1);

    public static string Version=>Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]??Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)??"0.4.28";

    public ClientServices(string directory,HttpMessageHandler? transport=null,HttpMessageHandler? downloadTransport=null,string? updateAssetSuffix=null,bool endpointEnabled=true,string? currentVersion=null)
    {
        _ = downloadTransport;
        _ = updateAssetSuffix;
        _ = endpointEnabled;
        http=transport==null?new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}):new HttpClient(transport);
        http.MaxResponseContentBufferSize=1048576;
        http.Timeout=TimeSpan.FromSeconds(15);
        this.currentVersion=string.IsNullOrWhiteSpace(currentVersion)?Version:currentVersion;
        Directory.CreateDirectory(directory);
        preferencesPath=Path.Combine(directory,"usage-preferences.json");
        try{preferences=JsonSerializer.Deserialize<UsagePreferences>(File.ReadAllText(preferencesPath),JsonDefaults.Options)??new();}catch(IOException){preferences=new();}catch(JsonException){preferences=new();}
        preferences.Enabled=false;
        preferences.DiagnosticsEnabled=false;
        preferences.InstallationId="";
        preferences.DiagnosticInstallationId="";
        preferences.OptInVersion=ExplicitOptInVersion;
        preferences.DiagnosticScopeVersion=CurrentDiagnosticScope;
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Everlong/"+this.currentVersion);
    }

    public bool NoticeWasConfirmed=>preferences.Confirmed&&preferences.DiagnosticNoticeVersion>=2;

    public object Preferences()
    {
        lock(diagnosticGate)return new{enabled=false,confirmed=preferences.Confirmed,diagnosticsEnabled=false,serviceAvailable=false,recipient=(string?)null,issueId=(string?)null};
    }

    public Task<object> ConfirmConsentAsync(){lock(diagnosticGate)return SetConsentAsync(false,true);}

    private void Save(){string temp=preferencesPath+".new";File.WriteAllText(temp,JsonSerializer.Serialize(preferences,JsonDefaults.Options));File.Move(temp,preferencesPath,true);}

    public Task<object> SetConsentAsync(bool enabled,bool confirmed)
    {
        _ = enabled;
        lock(diagnosticGate)
        {
            bool previousConfirmation=preferences.Confirmed;
            int previousNoticeVersion=preferences.DiagnosticNoticeVersion;
            preferences.Enabled=false;preferences.Confirmed|=confirmed;
            if(confirmed)preferences.DiagnosticNoticeVersion=2;
            preferences.InstallationId="";
            try{Save();}catch{preferences.Enabled=false;preferences.Confirmed=previousConfirmation;preferences.DiagnosticNoticeVersion=previousNoticeVersion;throw;}
            return Task.FromResult(Preferences());
        }
    }

    public bool DiagnosticsAllowed=>false;
    public int DiagnosticGeneration=>Volatile.Read(ref diagnosticGeneration);
    public DiagnosticTrace? BeginDiagnostic(string operation,bool background=false)=>null;

    public object SetDiagnosticConsent(bool enabled)
    {
        _ = enabled;
        lock(diagnosticGate)
        {
            preferences.DiagnosticsEnabled=false;
            preferences.DiagnosticInstallationId="";
            diagnosticGeneration++;
            try{Save();}catch{preferences.DiagnosticsEnabled=false;throw;}
            return Preferences();
        }
    }

    public string? RecordFailure(DiagnosticTrace trace,Exception error)=>null;

    public async Task<T> WithDiagnosticAsync<T>(string operation,Func<Task<T>> run,CancellationToken ct,bool background=false)=>await run();

    public Task SendDiagnosticAsync(DiagnosticTrace trace,Exception? error,CancellationToken ct)=>Task.CompletedTask;

    public Task SendFeedbackAsync(string message,CancellationToken ct)
        =>throw new InvalidOperationException("第三方反馈服务已关闭。");

    /// <summary>
    /// 只读探测开源上游（Muchuaner/safe-code）Release 版本号，仅用于界面提示，不下载也不跳转安装。
    /// </summary>
    public async Task<UpdateInfo> CheckUpdateAsync(bool force,CancellationToken ct)
    {
        await updateCheckGate.WaitAsync(ct);
        try
        {
            var now=DateTimeOffset.UtcNow;
            if(lastUpdate!=null&&now-lastCheck<TimeSpan.FromSeconds(force?30:21600)
                &&(!lastUpdateFromFallback||now<apiBlockedUntil))return lastUpdate;
            var installed=ReleaseNumber.Parse(currentVersion);
            if(installed==null)return new(currentVersion,null,UpToDateStatus,null,false);
            if(now>=apiBlockedUntil)
            {
                try
                {
                    using var request=new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/"+UpstreamRepository+"/releases?per_page=20");
                    request.Headers.Accept.ParseAdd("application/vnd.github+json");
                    using var response=await http.SendAsync(request,ct);
                    if(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                    {
                        apiBlockedUntil=RateLimitUntil(response);
                    }
                    else
                    {
                        apiBlockedUntil=DateTimeOffset.MinValue;
                        if(response.StatusCode==HttpStatusCode.NotFound)return CacheUpdate(new(currentVersion,null,UpToDateStatus,null,false));
                        response.EnsureSuccessStatusCode();
                        using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                        return CacheUpdate(SelectUpstreamRelease(doc.RootElement,installed));
                    }
                }
                catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
                catch(Exception e) when(e is HttpRequestException or IOException or JsonException or OperationCanceledException){}
            }
            var fallback=await ProbeUpstreamAtomAsync(installed,ct);
            if(fallback!=null)return CacheUpdate(fallback,fromFallback:true);
            return new(currentVersion,null,OfflineProbeStatus,null,false);
        }
        finally{updateCheckGate.Release();}
    }

    private UpdateInfo SelectUpstreamRelease(JsonElement releases,ReleaseNumber installed)
    {
        ReleaseNumber? bestNumber=null;
        string? bestVersion=null;
        foreach(var candidate in releases.EnumerateArray())
        {
            if(candidate.TryGetProperty("draft",out var draft)&&draft.ValueKind==JsonValueKind.True)continue;
            string tag=candidate.TryGetProperty("tag_name",out var t)?t.GetString()??"":"";
            string version=tag.StartsWith('v')?tag[1..]:tag;
            var number=ReleaseNumber.Parse(version);
            if(number==null)continue;
            if(number.Beta&&!installed.Beta)continue;
            if(number.CompareTo(installed)<=0)continue;
            if(number.CompareTo(bestNumber)>0){bestNumber=number;bestVersion=version;}
        }
        if(bestVersion==null)return new(currentVersion,null,UpToDateStatus,null,false);
        return new(currentVersion,bestVersion,"开源上游已有新版本 "+bestVersion+"，可评估讨论后再决定是否合并",null,false);
    }

    private async Task<UpdateInfo?> ProbeUpstreamAtomAsync(ReleaseNumber installed,CancellationToken ct)
    {
        try
        {
            using var request=new HttpRequestMessage(HttpMethod.Get,UpstreamReleasesAtom);
            request.Headers.Accept.ParseAdd("application/atom+xml, application/xml;q=0.9");
            using var response=await http.SendAsync(request,ct);
            response.EnsureSuccessStatusCode();
            string xml=await response.Content.ReadAsStringAsync(ct);
            XNamespace atom=AtomNamespace;
            using var reader=XmlReader.Create(new StringReader(xml),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=2097152});
            var feed=XDocument.Load(reader).Root;
            if(feed?.Name!=atom+"feed"||(string?)feed.Element(atom+"id")!=UpstreamReleasesFeedId)return null;
            ReleaseNumber? best=null;
            string? bestVersion=null;
            foreach(var link in feed.Elements(atom+"entry").Elements(atom+"link"))
            {
                if(((string?)link.Attribute("rel")??"alternate")!="alternate")continue;
                string? href=(string?)link.Attribute("href");
                if(href?.StartsWith(UpstreamReleaseTagPrefix,StringComparison.Ordinal)!=true)continue;
                string tag=Uri.UnescapeDataString(href[UpstreamReleaseTagPrefix.Length..]);
                string version=tag.StartsWith('v')?tag[1..]:tag;
                var number=ReleaseNumber.Parse(version);
                if(number==null)continue;
                if(number.Beta&&!installed.Beta)continue;
                if(number.CompareTo(installed)<=0)continue;
                if(number.CompareTo(best)>0){best=number;bestVersion=version;}
            }
            if(bestVersion==null)return new(currentVersion,null,UpToDateStatus,null,false);
            return new(currentVersion,bestVersion,"开源上游已有新版本 "+bestVersion+"，可评估讨论后再决定是否合并",null,false);
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
        catch(Exception e) when(e is HttpRequestException or IOException or XmlException or UriFormatException or OperationCanceledException){return null;}
    }

    private UpdateInfo CacheUpdate(UpdateInfo update,bool fromFallback=false)
    {
        lastCheck=DateTimeOffset.UtcNow;
        lastUpdateFromFallback=fromFallback;
        return lastUpdate=update;
    }

    private static DateTimeOffset RateLimitUntil(HttpResponseMessage response)
    {
        var now=DateTimeOffset.UtcNow;var until=now+TimeSpan.FromMinutes(5);bool parsed=false;
        if(response.Headers.RetryAfter is {} retry)
        {
            if(retry.Delta is {} delta){until=delta>DateTimeOffset.MaxValue-now?DateTimeOffset.MaxValue:now+delta;parsed=true;}
            else if(retry.Date is {} date){until=date;parsed=true;}
        }
        if(!parsed&&response.Headers.TryGetValues("X-RateLimit-Reset",out var values)&&long.TryParse(values.FirstOrDefault(),out var seconds)&&seconds>0)
        {
            try{until=DateTimeOffset.FromUnixTimeSeconds(seconds);parsed=true;}catch(ArgumentOutOfRangeException){}
        }
        if(!parsed||until<=now)until=now+TimeSpan.FromMinutes(5);
        return until;
    }

    internal static UpdateInfo ParseRelease(JsonElement root,string current,string assetSuffix="Setup-x64.exe")
    {
        string tag=root.GetProperty("tag_name").GetString()??"";string version=tag.StartsWith('v')?tag[1..]:tag;
        var latest=ReleaseNumber.Parse(version);var installed=ReleaseNumber.Parse(current);
        if(latest==null||installed==null||root.GetProperty("draft").GetBoolean()||(root.GetProperty("prerelease").GetBoolean()&&(!installed.Beta||!latest.Beta)))throw new IOException("版本信息无效。");
        string page="https://github.com/"+Repository+"/releases/tag/"+Uri.EscapeDataString(tag);
        if(latest.CompareTo(installed)<=0)return new(current,null,"已是最新版本",page);
        string name="Everlong-"+version+"-"+assetSuffix;bool valid=false;
        foreach(var asset in root.GetProperty("assets").EnumerateArray()){
            if(asset.GetProperty("name").GetString()!=name)continue;
            string digest=asset.TryGetProperty("digest",out var d)?d.GetString()??"":"";string url=asset.GetProperty("browser_download_url").GetString()??"";
            valid=System.Text.RegularExpressions.Regex.IsMatch(digest,"^sha256:[a-fA-F0-9]{64}$")&&url=="https://github.com/"+Repository+"/releases/download/"+tag+"/"+name&&asset.GetProperty("size").GetInt64() is >0 and <=1073741824;
        }
        return new(current,version,"发现新版本 "+version,page,valid);
    }

    public Task<DownloadedInstaller> DownloadUpdateAsync(Action<long,long> progress,CancellationToken ct)
        =>throw new InvalidOperationException("已关闭第三方在线更新下载。");

    public static async Task VerifyInstallerAsync(DownloadedInstaller installer,CancellationToken ct)
    {
        await using var file=File.OpenRead(installer.Path);var digest=await SHA256.HashDataAsync(file,ct);
        if(!Convert.ToHexString(digest).Equals(installer.Digest,StringComparison.OrdinalIgnoreCase))throw new IOException("安装文件已变化，请重新下载。");
    }

    public void Dispose()
    {
        lock(diagnosticGate)
        {
            if(disposed)return;
            disposed=true;diagnosticGeneration++;
        }
        http.Dispose();
    }
}
