using System;
using System.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>On-demand phone joining, shared by the waiting room and the in-game host screen.</summary>
    public sealed class RoomInvitePanel : MonoBehaviour
    {
        RectTransform panel;
        Text code, address, hint;
        QrCodeImage qr;
        Button close;
        GameObject previousSelection;
        string roomCode, roomUrl;
        public bool IsOpen => gameObject.activeSelf;
        public string EncodedUrl => qr.Text;

        public static RoomInvitePanel Create(RectTransform canvasRoot)
        {
            var root = Ui.Rect("Room Invite", canvasRoot).Fill();
            var view = root.gameObject.AddComponent<RoomInvitePanel>();
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true; canvas.sortingOrder = 250;
            root.gameObject.AddComponent<GraphicRaycaster>();
            var shade = Ui.Panel(root, "Dismiss", new Color(0, 0, 0, .38f), false);
            shade.rectTransform.Fill(); shade.raycastTarget = true;
            var dismiss = shade.gameObject.AddComponent<Button>(); dismiss.targetGraphic = shade;
            dismiss.onClick.AddListener(view.Close);
            var paper = Ui.Panel(root, "Panel", PlaceholderArt.Panel);
            paper.raycastTarget = true;
            view.panel = paper.rectTransform.Place(Vector2.one, Vector2.one, new Vector2(-28, -84), new Vector2(600, 650));
            var outline = paper.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(.64f, .43f, .15f, .8f); outline.effectDistance = new Vector2(2, -2);
            var title = Ui.Label(view.panel, "Title", "INVITE TO THE TABLE", 32, PlaceholderArt.Brass);
            title.rectTransform.Place(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -24), new Vector2(550, 46));
            view.code = Ui.Label(view.panel, "RoomCode", "", 40, PlaceholderArt.Bone);
            view.code.supportRichText = false;
            view.code.rectTransform.Place(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -76), new Vector2(550, 54));
            view.qr = QrCodeImage.Create(view.panel, "PhoneQr", 280);
            ((RectTransform)view.qr.transform).Place(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -142), new Vector2(280, 280));
            view.address = Ui.Label(view.panel, "PhoneAddress", "", 24, PlaceholderArt.Bone);
            view.address.supportRichText = false;
            view.address.resizeTextForBestFit = true; view.address.resizeTextMinSize = 18; view.address.resizeTextMaxSize = 24;
            view.address.rectTransform.Place(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -438), new Vector2(540, 58));
            view.hint = Ui.Label(view.panel, "Hint", "", 22, PlaceholderArt.Bone);
            view.hint.rectTransform.Place(new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -504), new Vector2(540, 62));
            view.close = Ui.Button(view.panel, "Close", "Back to the table", PlaceholderArt.Brass, PlaceholderArt.Ink, view.Close, 24);
            ((RectTransform)view.close.transform).Place(new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 24), new Vector2(340, 52));
            root.gameObject.SetActive(false);
            return view;
        }

        public void SetRoom(string value, string url)
        {
            roomCode = value; roomUrl = url;
            if (IsOpen) Render();
        }
        public void Open()
        {
            if (string.IsNullOrEmpty(roomCode)) return;
            previousSelection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            Render(); gameObject.SetActive(true);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(close.gameObject);
        }
        public void Close()
        {
            if (!this) return;
            gameObject.SetActive(false);
            if (qr) qr.SetText(null);
            if (EventSystem.current && previousSelection && previousSelection.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(previousSelection);
            previousSelection = null;
        }
        void Render()
        {
            string join = JoinUrl(roomUrl, roomCode);
            code.text = "ROOM " + roomCode;
            qr.SetText(join);
            address.text = join != null ? roomUrl : "Connect this computer to Wi-Fi or Ethernet.";
            hint.text = join != null ? "Scan with your phone on the same Wi-Fi.\nYour hand stays on your phone." : "A local network address is needed for phones to join.";
        }
        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
        }
        public static string JoinUrl(string url, string roomCode)
        {
            if (string.IsNullOrEmpty(roomCode) || !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || uri.IsLoopback ||
                string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo) ||
                uri.Host.TrimEnd('.').Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                uri.Host.TrimEnd('.').EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)) return null;
            if (IPAddress.TryParse(uri.Host, out var ip) &&
                (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))) return null;
            return new UriBuilder(uri) { Path = "/", Query = "code=" + Uri.EscapeDataString(roomCode), Fragment = "" }.Uri.AbsoluteUri;
        }
    }
}
