using System;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>In-game cast browser, eight-direction turntable and solo avatar selection.</summary>
    public sealed class CharacterPreview : MonoBehaviour
    {
        RectTransform root, portrait;
        Image art;
        Text direction, moodLabel, title, tagline, description, count;
        Button choose;
        int angle, mood, guestIndex;
        float pop;
        readonly string[] moods = { "angle", "blink", "worried", "smug", "shocked" };
        readonly string[] labels = { "THE POKER FACE", "NOT A CARE IN THE WORLD", "ABSOLUTELY NOT NERVOUS", "I MEANT TO DO THAT", "THAT WAS NOT THE PLAN" };
        public Action OnClose;
        public Action<string> OnChoose;
        public string SelectedId => DirectionalCharacterArt.Guests[guestIndex].Id;

        public void Build(RectTransform canvas)
        {
            var background = Ui.Panel(canvas, "Character Preview", PlaceholderArt.Hex("142c2b"), false);
            background.raycastTarget = true;
            root = background.rectTransform.Fill();
            var paper = Ui.Panel(root, "Character Sheet", PlaceholderArt.Bone);
            paper.rectTransform.Place(new Vector2(.5f,.5f), new Vector2(.5f,.5f), new Vector2(-340,0), new Vector2(780,880));
            paper.rectTransform.localRotation = Quaternion.Euler(0,0, -2);
            var stamp = Ui.Label(paper.transform, "Stamp", "THE HOUSE'S LEAST TRUSTED REGULAR", 23, PlaceholderArt.HellRed, TextAnchor.MiddleCenter, FontStyle.Bold);
            stamp.rectTransform.Place(new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-24),new Vector2(730,40));
            portrait = Ui.Rect("Portrait", paper.transform);
            portrait.Place(new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(0,25),new Vector2(730,730));
            art = portrait.gameObject.AddComponent<Image>();
            art.preserveAspect = true; art.raycastTarget = false;
            direction = Ui.Label(paper.transform,"Direction","",26,PlaceholderArt.Ink,TextAnchor.MiddleCenter,FontStyle.Bold);
            direction.rectTransform.Place(new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,44),new Vector2(700,42));
            count = Label("",21,490,430,PlaceholderArt.Brass,FontStyle.Bold);
            Button("PreviousGuest","‹",180,390,70,()=>SelectGuest(-1));
            Button("NextGuest","›",800,390,70,()=>SelectGuest(1));
            title = Label("",80,490,310,PlaceholderArt.Brass,FontStyle.Bold);
            title.resizeTextForBestFit=true;title.resizeTextMinSize=42;title.resizeTextMaxSize=80;
            tagline = Label("",23,490,220,PlaceholderArt.Bone,FontStyle.Bold);
            description = Label("",30,490,114,PlaceholderArt.Bone);
            moodLabel = Label(labels[0], 22, 490, -10, PlaceholderArt.Brass, FontStyle.Bold);
            Button("Previous", "‹", 300, -94, 106, () => Rotate(-1));
            Button("Expression", "Change expression", 490, -94, 250, () => {mood=(mood+1)%moods.Length;Render();});
            Button("Next", "›", 680, -94, 106, () => Rotate(1));
            Label("Every regular has a tell.\nUnfortunately, none of them are reliable.",24,490,-213,PlaceholderArt.Bone);
            Button("Back","Back",315,-352,240,()=>{Hide();OnClose?.Invoke();});
            choose = Button("Choose","Use for solo",640,-352,350,()=>{
                var guest=DirectionalCharacterArt.Guests[guestIndex];if(!guest.Playable)return;
                OnChoose?.Invoke(guest.Emoji);Hide();OnClose?.Invoke();
            });
            Hide();
        }

        Text Label(string text,int size,float x,float y,Color color,FontStyle style=FontStyle.Normal)
        {
            var t=Ui.Label(root,"Caption",text,size,color,TextAnchor.MiddleCenter,style);
            t.rectTransform.Place(new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(x,y),new Vector2(700,140));
            return t;
        }

        Button Button(string name,string label,float x,float y,float width,Action click)
        {
            var button=Ui.Button(root,name,label,PlaceholderArt.Brass,PlaceholderArt.Ink,click,29);
            ((RectTransform)button.transform).Place(new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(x,y),new Vector2(width,76));
            return button;
        }

        public void Open(){guestIndex=0;angle=0;mood=0;root.gameObject.SetActive(true);Render();}
        public void Hide(){if(root)root.gameObject.SetActive(false);}
        public void Rotate(int step){angle=(angle+step+8)%8;Render();}
        public void SelectGuest(int step){guestIndex=(guestIndex+step+DirectionalCharacterArt.Guests.Length)%DirectionalCharacterArt.Guests.Length;angle=0;Render();}
        void Render()
        {
            var guest=DirectionalCharacterArt.Guests[guestIndex];
            var sprite=DirectionalCharacterArt.Frame(guest.Id,angle,moods[mood]);
            art.sprite=sprite?sprite:PlaceholderArt.Character(guest.Emoji);
            title.text=guest.Name.ToUpperInvariant();tagline.text=guest.Tagline;description.text=guest.Description;
            count.text="MEET THE REGULARS   /   "+(guestIndex+1)+" OF "+DirectionalCharacterArt.Guests.Length;
            Ui.SetButton(choose,guest.Playable?"Use for solo":"House regular",guest.Playable);
            direction.text=DirectionalCharacterArt.DirectionNames[angle] + "   /   " + (angle*45) + "°";
            moodLabel.text=labels[mood];
            pop=.18f;
        }
        void Update()
        {
            if(!root || !root.gameObject.activeSelf)return;
            pop=Mathf.Max(0,pop-Time.unscaledDeltaTime);
            portrait.localScale=Vector3.one*(1 + Mathf.Sin(pop/.18f*Mathf.PI)*.025f);
            portrait.anchoredPosition=new Vector2(0,25+Mathf.Sin(Time.unscaledTime*1.8f)*3f);
        }
    }
}
