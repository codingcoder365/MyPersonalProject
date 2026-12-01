using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LiarsDen.Editor
{
    /// <summary>Documented workaround for the observed AMD/D3D12 device-hung editor crash.</summary>
    public static class ProjectRecovery
    {
        [MenuItem("The Racket/Use Direct3D 11 on Windows")]
        public static void UseD3D11()
        {
            var target = BuildTarget.StandaloneWindows64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 60;
            AssetDatabase.SaveAssets();
            Debug.Log("The Racket: Windows uses Direct3D 11. Restart the editor with -force-d3d11 if recovering from a GPU crash.");
        }
    }
}
