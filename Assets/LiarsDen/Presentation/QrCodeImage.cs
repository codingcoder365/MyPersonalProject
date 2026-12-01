using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>
    /// Shows a QR code (from <see cref="QrCode"/>) on a UI RawImage: dark modules on a light card with the
    /// 4-module quiet zone scanners need, point-filtered so it stays crisp at any size. Regenerates only when the
    /// text changes. Intended for the TV lobby: <c>http://&lt;LAN IP&gt;:&lt;port&gt;/?code=ABCD</c>, which the
    /// phone page already reads to prefill the room code.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class QrCodeImage : MonoBehaviour
    {
        static readonly Color32 DarkModule = new Color32(20, 14, 16, 255);
        static readonly Color32 LightModule = new Color32(255, 248, 236, 255);
        const int QuietZone = 4;

        RawImage image;
        Texture2D texture;
        string text;

        /// <summary>The encoded text, or null when nothing is shown.</summary>
        public string Text => text;

        /// <summary>QR version of the current symbol (0 when hidden).</summary>
        public int Version { get; private set; }

        public static QrCodeImage Create(Transform parent, string name, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage), typeof(QrCodeImage));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(size, size);
            var qr = go.GetComponent<QrCodeImage>();
            qr.image = go.GetComponent<RawImage>();
            qr.image.raycastTarget = false;
            qr.image.enabled = false;
            return qr;
        }

        /// <summary>Show <paramref name="value"/> as a QR code; null or empty (or too long) hides it.</summary>
        public void SetText(string value)
        {
            if (value == text) return;
            text = value;
            if (!image) image = GetComponent<RawImage>();
            QrMatrix matrix = null;
            if (!string.IsNullOrEmpty(value))
            {
                try { matrix = QrCode.Encode(value); }
                catch (System.ArgumentException) { matrix = null; }
            }
            if (matrix == null)
            {
                image.enabled = false;
                Version = 0;
                text = null;
                return;
            }

            int n = matrix.Size + QuietZone * 2;
            if (!texture || texture.width != n)
            {
                if (texture) Destroy(texture);
                texture = new Texture2D(n, n, TextureFormat.RGBA32, false)
                {
                    name = "Lobby QR code",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                };
            }
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int mx = x - QuietZone, my = y - QuietZone;
                    bool dark = mx >= 0 && my >= 0 && mx < matrix.Size && my < matrix.Size && matrix.Dark[my, mx];
                    // Texture rows start at the bottom; QR rows start at the top. Flip so it isn't mirrored.
                    pixels[(n - 1 - y) * n + x] = dark ? DarkModule : LightModule;
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            image.texture = texture;
            image.color = Color.white;
            image.enabled = true;
            Version = matrix.Version;
        }

        void OnDestroy()
        {
            if (texture) Destroy(texture);
        }
    }
}
