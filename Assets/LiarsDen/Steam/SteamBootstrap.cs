using System;
using UnityEngine;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using Steamworks;
#endif

namespace LiarsDen.Steam
{
    /// <summary>No Steam calls in Awake: initialization happens only after choosing Online.</summary>
    [DisallowMultipleComponent]
    public sealed class SteamBootstrap : MonoBehaviour
    {
        [Serializable] sealed class Settings { public uint appId; public bool allowDevelopmentAppId = true; }
        static SteamBootstrap owner;
        bool ownsClient;
        public bool IsInitialized { get; private set; }
        public uint AppId { get; private set; }
        public bool IsDevelopmentApp => AppId == 480;
        public string LastError { get; private set; }
        public event Action BeforeShutdown;

        public bool TryInitialize(out string error)
        {
            error = null;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (IsInitialized && SteamClient.IsValid && SteamClient.IsLoggedOn) return true;
            if (IsInitialized) Shutdown();
            if (owner != null && owner != this) return Fail("Steam is already owned by another game session.", out error);
            var settings = new Settings();
            var config = Resources.Load<TextAsset>("SteamSettings");
            if (config != null)
            {
                try { settings = JsonUtility.FromJson<Settings>(config.text) ?? settings; }
                catch (Exception) { return Fail("SteamSettings has invalid JSON.", out error); }
            }
            string overrideId = Environment.GetEnvironmentVariable("RACKET_STEAM_APP_ID");
            if (!string.IsNullOrWhiteSpace(overrideId))
            {
                if (!uint.TryParse(overrideId, out settings.appId) || settings.appId == 0)
                    return Fail("RACKET_STEAM_APP_ID must be a valid Steam App ID.", out error);
            }
            bool development = Application.isEditor || Debug.isDebugBuild;
            if (settings.appId == 0 && development && settings.allowDevelopmentAppId) settings.appId = 480;
            if (settings.appId == 0 || (settings.appId == 480 && (!development || !settings.allowDevelopmentAppId)))
                return Fail("Configure the game's production Steam App ID. App 480 is allowed only in Editor/development builds.", out error);
            if (SteamClient.IsValid) return Fail("Another Steam client is initialized in this process. Close it before starting this session.", out error);
            try
            {
                ownsClient = true; owner = this;
                SteamClient.Init(settings.appId, false);
                AppId = settings.appId;
                if (!SteamClient.IsLoggedOn) { Shutdown(); return Fail("Sign into the Steam desktop client, then try Online again.", out error); }
                IsInitialized = true; LastError = null;
                SteamNetworkingUtils.InitRelayNetworkAccess();
                return true;
            }
            catch (Exception ex)
            {
                if (ownsClient) Shutdown();
                return Fail("Steam could not start. Run the Steam desktop client and check the App ID. " + ex.Message, out error);
            }
#else
            return Fail("Steam online currently supports Windows 64-bit builds.", out error);
#endif
        }

        bool Fail(string message, out string error) { LastError = error = message; return false; }
        void Update()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (!IsInitialized || !ownsClient) return;
            try { SteamClient.RunCallbacks(); }
            catch (Exception ex) { Debug.LogWarning("Steam callback stopped: " + ex.Message); Shutdown(); }
#endif
        }

        public void Shutdown()
        {
            if (!ownsClient) return;
            // Voice subscribers stop native recording while Steam is still alive; the bridge then closes its lobby.
            if (BeforeShutdown != null)
                foreach (Action handler in BeforeShutdown.GetInvocationList())
                    try { handler(); } catch (Exception ex) { Debug.LogWarning(ex.Message); }
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            try { if (SteamClient.IsValid) SteamClient.Shutdown(); }
            catch (Exception ex) { Debug.LogWarning("Steam shutdown: " + ex.Message); }
#endif
            IsInitialized = false; ownsClient = false; AppId = 0;
            if (owner == this) owner = null;
        }
        void OnDisable() => Shutdown();
        void OnDestroy() => Shutdown();
        void OnApplicationQuit() => Shutdown();
    }
}
