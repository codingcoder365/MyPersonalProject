using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace LiarsDen.Presentation
{
    public enum PlayerWorkStage { Idle, Startup, NetworkEvents, CoreTick, RenderView, WorldPresentation, UiPresentation, SceneEvents, CharacterArt }
    public enum DiagnosticEvent { Status, Stall, Recovered, DisplayChange }

    /// <summary>Only public numeric context. No names, cards, room/connection identifiers, or free-form data.</summary>
    public readonly struct PlayerDiagnosticSample
    {
        public readonly PlayerWorkStage Work;
        public readonly int Mode, Phase, Scene, PullStage, Version, Seats, DisplayFlags;
        public readonly long MainAgeMs, StageAgeMs, Frames;
        public readonly bool Paused, Focused;
        public PlayerDiagnosticSample(PlayerWorkStage work,int mode,int phase,int scene,int pullStage,int version,int seats,
            int flags,long mainAge,long stageAge,long frames,bool paused,bool focused)
        { Work=work;Mode=mode;Phase=phase;Scene=scene;PullStage=pullStage;Version=version;Seats=seats;DisplayFlags=flags;
          MainAgeMs=mainAge;StageAgeMs=stageAge;Frames=frames;Paused=paused;Focused=focused; }

        public string Line(DiagnosticEvent kind,DateTime utc)
        {
            // Fixed keys and integer fields deliberately exclude every private gameplay value.
            return utc.ToString("O",CultureInfo.InvariantCulture)+" event="+kind+" stage="+Work+
                " mainAgeMs="+MainAgeMs+" stageAgeMs="+StageAgeMs+" frames="+Frames+
                " mode="+Mode+" phase="+Phase+" scene="+Scene+" pullStage="+PullStage+" version="+Version+
                " seats="+Seats+" paused="+(Paused?1:0)+" focused="+(Focused?1:0)+" displayFlags="+DisplayFlags;
        }
    }

    /// <summary>Lock-free, allocation-free heartbeat/Mark; Observe allocates once per changed public context.</summary>
    public sealed class PlayerDiagnosticState
    {
        public const string BrokenVSyncPrefix = "Direct3D: detected that vsync is broken (it does not limit frame rate properly).";
        sealed class Context
        {
            public readonly int Mode,Phase,Scene,PullStage,Version,Seats;
            public Context(int mode,int phase,int scene,int pullStage,int version,int seats)
            { Mode=mode;Phase=phase;Scene=scene;PullStage=pullStage;Version=version;Seats=seats; }
        }
        readonly long frequency;
        Context context=new Context(-1,-1,-1,-1,0,0);
        long heartbeat,stageAt,frames;
        int stage,paused,focused=1,warningSeen,fallbackApplied;
        public PlayerDiagnosticState(long start,long frequency)
        { if(frequency<=0)throw new ArgumentOutOfRangeException(nameof(frequency));this.frequency=frequency;heartbeat=stageAt=start;stage=(int)PlayerWorkStage.Startup; }
        public bool WarningSeen => Volatile.Read(ref warningSeen)!=0;
        public bool FallbackApplied => Volatile.Read(ref fallbackApplied)!=0;
        public void Pulse(long now) {Interlocked.Exchange(ref heartbeat,now);Interlocked.Increment(ref frames);}
        public void Mark(PlayerWorkStage value,long now)
        {
            int next=(int)value; if(next<0||next>(int)PlayerWorkStage.CharacterArt)next=0;
            Interlocked.Exchange(ref stage,next);Interlocked.Exchange(ref stageAt,now);Interlocked.Exchange(ref heartbeat,now);
        }
        public void Observe(int mode,int phase,int version,int seats,int scene=-1,int pullStage=-1)
        {
            mode=mode>=0&&mode<=1?mode:-1;phase=phase>=0&&phase<=2?phase:-1;scene=scene>=0&&scene<=2?scene:-1;
            pullStage=scene==2&&pullStage>=0&&pullStage<=1?pullStage:-1;version=Math.Max(0,version);seats=Math.Max(0,Math.Min(4,seats));
            var old=Volatile.Read(ref context);
            if(old.Mode==mode&&old.Phase==phase&&old.Version==version&&old.Seats==seats&&old.Scene==scene&&old.PullStage==pullStage)return;
            Interlocked.Exchange(ref context,new Context(mode,phase,scene,pullStage,version,seats));
        }
        public void SetPaused(bool value,long now) {Volatile.Write(ref paused,value?1:0);Interlocked.Exchange(ref heartbeat,now);}
        public void SetFocused(bool value)=>Volatile.Write(ref focused,value?1:0);
        public void ObserveLog(string message)
        { if(IsBrokenVSyncWarning(message))Interlocked.Exchange(ref warningSeen,1); }
        public static bool IsBrokenVSyncWarning(string message)=>message!=null&&message.StartsWith(BrokenVSyncPrefix,StringComparison.Ordinal);
        public bool NeedsFallback(bool standalone,bool allowed)=>standalone&&allowed&&WarningSeen&&!FallbackApplied;
        public void AppliedFallback()=>Interlocked.Exchange(ref fallbackApplied,1);
        public PlayerDiagnosticSample Read(long now)
        {
            var c=Volatile.Read(ref context);
            return new PlayerDiagnosticSample((PlayerWorkStage)Volatile.Read(ref stage),c.Mode,c.Phase,c.Scene,c.PullStage,c.Version,c.Seats,
                (WarningSeen?1:0)|(FallbackApplied?2:0),Age(now,Interlocked.Read(ref heartbeat)),Age(now,Interlocked.Read(ref stageAt)),
                Interlocked.Read(ref frames),Volatile.Read(ref paused)!=0,Volatile.Read(ref focused)!=0);
        }
        long Age(long now,long at)=>(long)Math.Max(0,(now-at)*1000.0/frequency);
    }

    /// <summary>Worker-owned timer. Finite event rate even while the Unity main thread is completely stalled.</summary>
    public sealed class PlayerDiagnosticMonitor
    {
        readonly long frequency;
        long nextStatus;
        bool stalled;
        int previousFlags;
        public PlayerDiagnosticMonitor(long start,long frequency)
        {this.frequency=frequency;nextStatus=start;}
        public bool Poll(long now,PlayerDiagnosticSample sample,out DiagnosticEvent kind)
        {
            bool late=!sample.Paused&&sample.MainAgeMs>2000;
            if(late&&!stalled){stalled=true;kind=DiagnosticEvent.Stall;}
            else if(!late&&stalled){stalled=false;kind=DiagnosticEvent.Recovered;}
            else if(sample.DisplayFlags!=previousFlags)kind=DiagnosticEvent.DisplayChange;
            else if(now>=nextStatus)kind=DiagnosticEvent.Status;
            else{kind=default;return false;}
            previousFlags=sample.DisplayFlags;nextStatus=now+5*frequency;return true;
        }
    }

    /// <summary>One worker owns this file pair. Bounded to two files; no shared gameplay locks or Unity APIs.</summary>
    public sealed class PlayerDiagnosticFile
    {
        public const int DefaultLimit=256*1024;
        readonly string path,previous;
        readonly int limit;
        static readonly Encoding Utf8=new UTF8Encoding(false);
        public PlayerDiagnosticFile(string directory,int maximumBytes=DefaultLimit)
        {path=Path.Combine(directory,"player-diagnostics.log");previous=path+".previous";limit=Math.Max(1024,Math.Min(DefaultLimit,maximumBytes));}
        public void Append(string line)
        {
            if(line==null)return;
            if(line.Length>768)line=line.Substring(0,768);
            while(Utf8.GetByteCount(line)+Utf8.GetByteCount(Environment.NewLine)>limit)line=line.Substring(0,line.Length/2);
            byte[] bytes=Utf8.GetBytes(line+Environment.NewLine);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if(File.Exists(path)&&new FileInfo(path).Length+bytes.Length>limit)
            {
                if(File.Exists(previous))File.Delete(previous);
                File.Move(path,previous);
            }
            using(var stream=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read))stream.Write(bytes,0,bytes.Length);
        }
    }

    public sealed class PlayerDiagnosticWorker
    {
        readonly PlayerDiagnosticState state;
        readonly PlayerDiagnosticFile file;
        readonly Thread thread;
        readonly ManualResetEvent stop=new ManualResetEvent(false);
        int stopping;
        public PlayerDiagnosticWorker(PlayerDiagnosticState state,string directory)
        {
            this.state=state??throw new ArgumentNullException(nameof(state));file=new PlayerDiagnosticFile(directory);
            thread=new Thread(Run){IsBackground=true,Name="Racket public stall diagnostics"};
            try{thread.Start();}catch{stop.Dispose();throw;}
        }
        void Run()
        {
            try
            {
                var monitor=new PlayerDiagnosticMonitor(Stopwatch.GetTimestamp(),Stopwatch.Frequency);
                do
                {
                    long now=Stopwatch.GetTimestamp();var sample=state.Read(now);
                    if(monitor.Poll(now,sample,out var kind))file.Append(sample.Line(kind,DateTime.UtcNow));
                }while(!stop.WaitOne(500));
            }
            catch(IOException){ } // A locked/full/unavailable diagnostic folder must never stop gameplay.
            catch(UnauthorizedAccessException){ }
            catch(NotSupportedException){ }
            catch(System.Security.SecurityException){ }
            catch(ArgumentException){ }
            finally{stop.Dispose();}
        }
        /// <summary>Never wait for disk I/O on the main thread. A slow final write may finish on the background thread.</summary>
        public bool Stop(int maximumWaitMs=50)
        {
            if(Interlocked.Exchange(ref stopping,1)==0){try{stop.Set();}catch(ObjectDisposedException){}}
            return !thread.IsAlive||thread.Join(Math.Max(0,Math.Min(100,maximumWaitMs)));
        }
    }
}
