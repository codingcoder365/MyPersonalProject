using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using LiarsDen.Core;
using UnityEngine;

namespace LiarsDen.Presentation
{
    /// <summary>Standalone public-state stall evidence, with an exact-warning-only display pacing fallback.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerDiagnostics : MonoBehaviour
    {
        static PlayerDiagnostics instance;
        static PlayerDiagnosticState active;
        PlayerDiagnosticState state;
        PlayerDiagnosticWorker worker;
        bool standalone,allowFallback;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics(){instance=null;active=null;}

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            // Editor tests and player test runners must not create files, workers or change frame pacing.
#if UNITY_STANDALONE && !UNITY_EDITOR && !UNITY_INCLUDE_TESTS
            if(CanRun(Application.isEditor,Application.isBatchMode,Application.platform,Environment.GetCommandLineArgs())&&!instance)
                new GameObject("Player diagnostics").AddComponent<PlayerDiagnostics>();
#endif
        }
        public static bool CanRun(bool editor,bool batch,RuntimePlatform platform,string[] arguments)
        {
            if(editor||batch||(platform!=RuntimePlatform.WindowsPlayer&&platform!=RuntimePlatform.LinuxPlayer&&platform!=RuntimePlatform.OSXPlayer))return false;
            return !Has(arguments,"-runTests")&&!Has(arguments,"-racket-no-diagnostics");
        }
        static bool Has(string[] args,string value)
        {if(args!=null)foreach(string arg in args)if(string.Equals(arg,value,StringComparison.OrdinalIgnoreCase))return true;return false;}

        void Awake()
        {
            string[] args=Environment.GetCommandLineArgs();
            standalone=CanRun(Application.isEditor,Application.isBatchMode,Application.platform,args);
            if(!standalone){enabled=false;return;}
            if(instance&&instance!=this){Destroy(gameObject);return;}
            instance=this;DontDestroyOnLoad(gameObject);
            allowFallback=!Has(args,"-racket-no-vsync-fallback");
            state=new PlayerDiagnosticState(Stopwatch.GetTimestamp(),Stopwatch.Frequency);
            state.SetFocused(Application.isFocused);
            Volatile.Write(ref active,state);
            // Path is acquired on the main thread, but all directory/file operations happen on the worker.
            try
            {
                worker=new PlayerDiagnosticWorker(state,Path.Combine(Application.persistentDataPath,"Diagnostics"));
                Application.logMessageReceivedThreaded+=ThreadedLog;
            }
            catch(SystemException)
            {
                Volatile.Write(ref active,null);state=null;enabled=false;
                UnityEngine.Debug.LogWarning("The Racket diagnostics could not start; gameplay remains available.");
            }
        }

        /// <summary>Fixed enum only; may be called around expensive main-thread stages without allocating.</summary>
        public static void Mark(PlayerWorkStage stage)=>Volatile.Read(ref active)?.Mark(stage,Stopwatch.GetTimestamp());
        /// <summary>Only public enum/scalar values; no Game, Player, hand or network objects are accepted.</summary>
        public static void Observe(GameMode mode,Phase phase,int version,int participatingSeats,SceneKind? scene=null,PullStage? pullStage=null)
            =>Volatile.Read(ref active)?.Observe((int)mode,(int)phase,version,participatingSeats,scene.HasValue?(int)scene.Value:-1,pullStage.HasValue?(int)pullStage.Value:-1);
        public static void ObserveMenu()=>Volatile.Read(ref active)?.Observe(-1,-1,0,0);

        static void ThreadedLog(string message,string stackTrace,LogType type)
        {
            // Do not retain message/stack, log recursively, or access any Unity object here.
            Volatile.Read(ref active)?.ObserveLog(message);
        }
        void Update()
        {
            if(state==null)return;
            state.Pulse(Stopwatch.GetTimestamp());
            if(state.NeedsFallback(standalone,allowFallback))
            {
                QualitySettings.vSyncCount=0;
                Application.targetFrameRate=60;
                state.AppliedFallback();
                UnityEngine.Debug.Log("The Racket display: Unity reported broken Direct3D vsync; using a software 60 fps cap (vSyncCount=0). Diagnostic mitigation, not a confirmed freeze fix. Disable with -racket-no-vsync-fallback.");
            }
        }
        void OnApplicationPause(bool value)=>state?.SetPaused(value,Stopwatch.GetTimestamp());
        void OnApplicationFocus(bool value)=>state?.SetFocused(value);
        void OnApplicationQuit()=>Shutdown();
        void OnDisable()=>Shutdown();
        void OnDestroy()=>Shutdown();
        void Shutdown()
        {
            if(state!=null)
            {
                Application.logMessageReceivedThreaded-=ThreadedLog;
                Interlocked.CompareExchange(ref active,null,state);
            }
            worker?.Stop(50);worker=null;state=null;
            if(instance==this)instance=null;
        }
    }
}
