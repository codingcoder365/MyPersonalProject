using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace LiarsDen.Presentation.Tests
{
    public sealed class PlayerDiagnosticsTests
    {
        string directory;
        string TemporaryDirectory()
        {
            directory=Path.Combine(Path.GetTempPath(),"RacketDiagnosticsTests-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);return directory;
        }
        [TearDown]
        public void Cleanup()
        {
            if(directory==null||!Directory.Exists(directory))return;
            Assert.That(Path.GetFullPath(directory),Does.StartWith(Path.GetFullPath(Path.GetTempPath())));
            foreach(string file in Directory.GetFiles(directory))File.Delete(file);
            Directory.Delete(directory);directory=null;
        }

        [Test]
        public void MainThreadStallIsDetectedOnce_ReportsBoundedStatus_ThenRecovery()
        {
            var state=new PlayerDiagnosticState(0,1000);var monitor=new PlayerDiagnosticMonitor(0,1000);
            state.Observe(0,0,42,3,2,0);state.Mark(PlayerWorkStage.CoreTick,100);
            Assert.That(monitor.Poll(100,state.Read(100),out var kind),Is.True);Assert.That(kind,Is.EqualTo(DiagnosticEvent.Status));
            Assert.That(monitor.Poll(2100,state.Read(2100),out _),Is.False,"Threshold is strictly over two seconds.");
            Assert.That(monitor.Poll(2101,state.Read(2101),out kind),Is.True);Assert.That(kind,Is.EqualTo(DiagnosticEvent.Stall));
            var stalled=state.Read(2101);Assert.That(stalled.Work,Is.EqualTo(PlayerWorkStage.CoreTick));Assert.That(stalled.Version,Is.EqualTo(42));
            Assert.That(monitor.Poll(2600,state.Read(2600),out _),Is.False,"No half-second log flood during a stall.");
            Assert.That(monitor.Poll(7101,state.Read(7101),out kind),Is.True);Assert.That(kind,Is.EqualTo(DiagnosticEvent.Status));
            state.Mark(PlayerWorkStage.Idle,7300);state.Pulse(7300);
            Assert.That(monitor.Poll(7301,state.Read(7301),out kind),Is.True);Assert.That(kind,Is.EqualTo(DiagnosticEvent.Recovered));
            state.SetPaused(true,7400);
            Assert.That(monitor.Poll(20000,state.Read(20000),out kind),Is.True);Assert.That(kind,Is.EqualTo(DiagnosticEvent.Status));
        }

        [Test]
        public void CharacterArtStallKeepsItsFixedPublicStageTag()
        {
            var state=new PlayerDiagnosticState(0,1000);
            state.Observe(1,1,23,4,2,1);
            state.Mark(PlayerWorkStage.CharacterArt,100);
            var sample=state.Read(3100);
            Assert.That(sample.Work,Is.EqualTo(PlayerWorkStage.CharacterArt));
            Assert.That(sample.StageAgeMs,Is.EqualTo(3000));
            Assert.That(sample.Line(DiagnosticEvent.Stall,DateTime.UnixEpoch),Does.Contain("stage=CharacterArt").And.Contain("scene=2 pullStage=1"));
            state.Mark(PlayerWorkStage.Idle,3200);
            Assert.That(state.Read(3201).Work,Is.EqualTo(PlayerWorkStage.Idle));
        }
        [Test]
        public void OnlyExactKnownWarningArmsStandaloneFallback_AndOnlyOnce()
        {
            var state=new PlayerDiagnosticState(0,1000);
            foreach(var text in new[]{"vsync is broken","Direct3D: detected that using refresh rate causes time drift.",
                "Direct3D: detected that IDXGISwapChain::GetFrameStatistics is broken",null})state.ObserveLog(text);
            Assert.That(state.WarningSeen,Is.False);Assert.That(state.NeedsFallback(true,true),Is.False);
            state.ObserveLog(PlayerDiagnosticState.BrokenVSyncPrefix+" Delta time will now be calculated using cpu-side time stampling until the game window is moved.");
            Assert.That(state.WarningSeen,Is.True);Assert.That(state.NeedsFallback(false,true),Is.False);
            Assert.That(state.NeedsFallback(true,false),Is.False);Assert.That(state.NeedsFallback(true,true),Is.True);
            state.AppliedFallback();Assert.That(state.NeedsFallback(true,true),Is.False);
            Assert.That(state.Read(0).DisplayFlags,Is.EqualTo(3));
        }

        [Test]
        public void EditorBatchAndPlayerTestRunnersCannotStartDiagnosticEffects()
        {
            Assert.That(PlayerDiagnostics.CanRun(true,false,RuntimePlatform.WindowsPlayer,null),Is.False);
            Assert.That(PlayerDiagnostics.CanRun(false,true,RuntimePlatform.WindowsPlayer,null),Is.False);
            Assert.That(PlayerDiagnostics.CanRun(false,false,RuntimePlatform.WindowsPlayer,new[]{"-runTests"}),Is.False);
            Assert.That(PlayerDiagnostics.CanRun(false,false,RuntimePlatform.Android,null),Is.False);
            Assert.That(PlayerDiagnostics.CanRun(false,false,RuntimePlatform.WindowsPlayer,new[]{"-racket-no-diagnostics"}),Is.False);
            Assert.That(PlayerDiagnostics.CanRun(false,false,RuntimePlatform.WindowsPlayer,null),Is.True);
            int sync=QualitySettings.vSyncCount,rate=Application.targetFrameRate;
            var go=new GameObject("Diagnostics editor isolation test");
            try{Assert.That(go.AddComponent<PlayerDiagnostics>().enabled,Is.False);Assert.That(QualitySettings.vSyncCount,Is.EqualTo(sync));Assert.That(Application.targetFrameRate,Is.EqualTo(rate));}
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }

        [Test]
        public void SnapshotIsNumericPublicContext_AndNormalizesUnsupportedValues()
        {
            var state=new PlayerDiagnosticState(0,1000);state.Observe(0,1,123,4,0,1);state.Mark((PlayerWorkStage)999,10);
            var sample=state.Read(11);Assert.That(sample.PullStage,Is.EqualTo(-1),"Pull stage never applied to a deck reveal.");
            Assert.That(sample.Work,Is.EqualTo(PlayerWorkStage.Idle));
            string line=sample.Line(DiagnosticEvent.Status,new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc));
            Assert.That(line,Does.Contain("mode=0 phase=1 scene=0 pullStage=-1 version=123 seats=4"));
            foreach(string forbidden in new[]{"hand","name","token","code","bullet","dead","jam","connection","steam"})
                Assert.That(line.ToLowerInvariant(),Does.Not.Contain(forbidden));
            Assert.That(typeof(PlayerDiagnosticSample).GetFields().All(f=>f.FieldType!=typeof(string)),Is.True);
            state.Observe(999,999,-3,99,999,999);sample=state.Read(11);
            Assert.That(sample.Mode,Is.EqualTo(-1));Assert.That(sample.Version,Is.Zero);Assert.That(sample.Seats,Is.EqualTo(4));
        }

        [Test]
        public void RotatedLogsRemainWithinTwoBoundedFiles()
        {
            var sink=new PlayerDiagnosticFile(TemporaryDirectory(),1024);
            for(int i=0;i<100;i++)sink.Append("record="+i+" "+new string('x',200));
            sink.Append(new string('\u03bb',768));
            var files=Directory.GetFiles(directory);Assert.That(files.Length,Is.EqualTo(2));
            foreach(string path in files)Assert.That(new FileInfo(path).Length,Is.LessThanOrEqualTo(1024));
            Assert.That(files.All(p=>Path.GetFileName(p)=="player-diagnostics.log"||Path.GetFileName(p)=="player-diagnostics.log.previous"),Is.True);
        }

        [Test]
        public void UnavailableDiagnosticDirectoryStopsOnlyTheWorker()
        {
            string root=TemporaryDirectory();string occupied=Path.Combine(root,"occupied");
            File.WriteAllText(occupied,"An existing file cannot be a directory.");
            long now=Stopwatch.GetTimestamp();
            var worker=new PlayerDiagnosticWorker(new PlayerDiagnosticState(now,Stopwatch.Frequency),occupied);
            try
            {
                Assert.That(SpinWait.SpinUntil(()=>worker.Stop(10),2000),Is.True);
                Assert.That(File.ReadAllText(occupied),Is.EqualTo("An existing file cannot be a directory."));
            }
            finally{worker.Stop(100);}
        }

        [Test]
        public void BackgroundWorkerWritesStallWithoutMainThreadPulses_AndStopsBoundedly()
        {
            string path=Path.Combine(TemporaryDirectory(),"player-diagnostics.log");
            long now=Stopwatch.GetTimestamp();var state=new PlayerDiagnosticState(now-3*Stopwatch.Frequency,Stopwatch.Frequency);
            state.Observe(1,1,17,2);var worker=new PlayerDiagnosticWorker(state,directory);
            try
            {
                Assert.That(SpinWait.SpinUntil(()=>File.Exists(path)&&new FileInfo(path).Length>0,2000),Is.True);
                var watch=Stopwatch.StartNew();bool stopped=worker.Stop(100);watch.Stop();
                Assert.That(watch.ElapsedMilliseconds,Is.LessThan(1000),"Shutdown must never wait indefinitely for the logger.");
                Assert.That(stopped,Is.True);Assert.That(File.ReadAllText(path),Does.Contain("event=Stall").And.Contain("mode=1"));
            }
            finally{worker.Stop(100);}
        }
    }
}
