using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LiarsDen.Editor
{
    public static class BuildPlaytest
    {
        [Serializable] sealed class Report
        {
            public string state, startedUtc, finishedUtc, output, error;
            public int errors, warnings;
            public ulong bytes;
        }

        [MenuItem("The Racket/Build Windows Playtest")]
        public static void QueueWindowsBuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
                throw new InvalidOperationException("Stop Play mode and any current build first.");
            Directory.CreateDirectory("work");
            var report = new Report { state = "queued", startedUtc = DateTime.UtcNow.ToString("O"), output = "Builds/WindowsPlaytest/TheRacket.exe" };
            Save(report);
            // update also runs while the editor is unfocused; delayCall can wait for an inspector repaint.
            EditorApplication.CallbackFunction start = null;
            start = () => { EditorApplication.update -= start; Build(report); };
            EditorApplication.update += start;
            EditorApplication.QueuePlayerLoopUpdate();
        }

        static void Build(Report report)
        {
            try
            {
                report.state = "building"; Save(report);
                ProjectRecovery.UseD3D11();
                Directory.CreateDirectory(Path.GetDirectoryName(report.output));
                var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/LiarsDen/Scenes/Solo.unity" },
                    locationPathName = report.output,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.Development | BuildOptions.CompressWithLz4HC
                });
                report.state = result.summary.result.ToString();
                report.errors = result.summary.totalErrors; report.warnings = result.summary.totalWarnings;
                report.bytes = result.summary.totalSize;
            }
            catch (Exception ex) { report.state = "Failed"; report.error = ex.ToString(); }
            finally { report.finishedUtc = DateTime.UtcNow.ToString("O"); Save(report); }
        }

        static void Save(Report report) => File.WriteAllText("work/windows-build-report.json", JsonUtility.ToJson(report, true));
    }
}
