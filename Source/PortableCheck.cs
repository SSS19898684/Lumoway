using Microsoft.Web.WebView2.Wpf;

namespace GuideRunner;

// Offline packaging check. Use a separate browser profile and no global hotkeys.
internal static class PortableCheck {
    internal static int Run(Application app) {
        using var web=new WebView2();
        var host=new Window {Content=web,Width=320,Height=240,ShowInTaskbar=false,ShowActivated=false,
            WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-4000};
        using var log=new StreamWriter("portable-check.log"){AutoFlush=true};
        async Task Check(){
            using(var decoder=new Decoder()){
                decoder.Feed(new byte[3200],(_,_)=>{});
                log.WriteLine("PASS speech and keyword models");
            }
            _=OpenCvSharp.Cv2.GetVersionString();
            log.WriteLine("PASS OpenCV");
            string expected=Path.Combine(AppContext.BaseDirectory,"WebView2","msedgewebview2.exe");
            bool bundled=File.Exists(expected);
            var env=await BiliSession.EnvironmentFor(true,bundled);
            await web.EnsureCoreWebView2Async(env);
            using var browser=Process.GetProcessById((int)web.CoreWebView2.BrowserProcessId);
            if(bundled&&!string.Equals(browser.MainModule?.FileName,expected,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected WebView2 runtime");
            log.WriteLine("PASS "+(bundled?"bundled":"system")+" WebView2 "+env.BrowserVersionString);
            var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            web.NavigationCompleted+=(_,e)=>ready.TrySetResult(e.IsSuccess);
            web.NavigateToString("<!doctype html><video></video><canvas></canvas>");
            if(!await ready.Task||await web.ExecuteScriptAsync("""
                !!(document.querySelector('canvas').getContext('2d') &&
                   document.querySelector('video').canPlayType('video/mp4; codecs="avc1.42E01E"'))
                """)!="true")throw new InvalidOperationException("WebView2 video/canvas check failed");
            log.WriteLine("PASS HTML video capability and canvas");
        }
        host.Loaded+=async(_,_)=>{
            try{await Check().WaitAsync(TimeSpan.FromSeconds(45));app.Shutdown(0);}
            catch(Exception e){log.WriteLine(e);app.Shutdown(1);}
        };
        return app.Run(host);
    }
}
