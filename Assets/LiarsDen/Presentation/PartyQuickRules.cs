using LiarsDen.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LiarsDen.Presentation
{
    /// <summary>A TV-only, single-page explanation. Visibility is owned by the room controller, never a timer.</summary>
    public sealed class PartyQuickRules : MonoBehaviour
    {
        RectTransform panel;
        Text title, subtitle, host;
        readonly RectTransform[] steps = new RectTransform[4];
        readonly Text[] headings = new Text[4], descriptions = new Text[4];
        readonly GameObject[] deckArt = new GameObject[4], pokerArt = new GameObject[4];
        public bool IsOpen => gameObject.activeSelf;

        public static PartyQuickRules Create(RectTransform parent)
        {
            var root = Ui.Rect("Party Quick Rules",parent).Fill();
            var view = root.gameObject.AddComponent<PartyQuickRules>();
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true; canvas.sortingOrder = 240;
            root.gameObject.AddComponent<GraphicRaycaster>();
            var shade = Ui.Panel(root,"Backdrop",new Color(.02f,.018f,.025f,.94f),false);
            shade.rectTransform.Fill(); shade.raycastTarget = true;
            view.panel = Ui.Rect("Page",root).Fill();
            view.title = Label(view.panel,"Title","",52,PlaceholderArt.Bone,0,435,1700,76);
            view.title.font = Ui.DisplayFont;
            view.subtitle = Label(view.panel,"Subtitle","",27,new Color(.82f,.8f,.74f),0,363,1600,48);
            for(int i=0;i<4;i++)
            {
                var card = Ui.Panel(view.panel,"Step "+(i+1),new Color(.12f,.115f,.13f,.9f));
                view.steps[i] = card.rectTransform.Place(Vector2.one*.5f,Vector2.one*.5f,
                    new Vector2(i%2==0?-425:425,i<2?167:-124),new Vector2(800,260));
                var number = Label(view.steps[i],"Number",(i+1).ToString(),23,PlaceholderArt.Brass,-357,99,40,40);
                number.fontStyle = FontStyle.Bold;
                view.headings[i] = Label(view.steps[i],"Heading","",31,PlaceholderArt.Bone,94,75,550,58,TextAnchor.MiddleLeft);
                view.descriptions[i] = Label(view.steps[i],"Description","",26,PlaceholderArt.Bone,94,-37,550,160,TextAnchor.UpperLeft);
                view.descriptions[i].lineSpacing = 1.06f;
                var d = Ui.Rect("Deck art",view.steps[i]);
                d.Place(Vector2.one*.5f,Vector2.one*.5f,new Vector2(-277,-12),new Vector2(180,180));
                view.deckArt[i] = d.gameObject;
                var p = Ui.Rect("Poker art",view.steps[i]);
                p.Place(Vector2.one*.5f,Vector2.one*.5f,new Vector2(-277,-12),new Vector2(180,180));
                view.pokerArt[i] = p.gameObject;
                BuildArt(d,p,i);
            }
            Label(view.panel,"ContinueHint","Host taps Continue on their phone",31,PlaceholderArt.Bone,0,-373,1600,52);
            view.host = Label(view.panel,"Host","",23,new Color(.76f,.74f,.7f),0,-423,1600,40);
            view.host.supportRichText = false;
            view.Hide(); return view;
        }

        public void Show(GameMode mode,string punishment,string hostname,string deckRule = "standard",int maxPlayCards = 3)
        {
            bool deck = mode == GameMode.Deck, moonshine = punishment != "revolver";
            title.text = deck ? "LIAR’S DECK" : "LIAR’S POKER";
            bool shifty = deck && deckRule == "shifty";
            subtitle.text = deck ? shifty ? "Shifty Deck · 20 cards · 4, 6 and 8 copies of K/Q/A + 2 wild Jokers"
                : "20 cards: 6 Kings · 6 Queens · 6 Aces · 2 Jokers (wild)"
                : "Texas Hold’em with a dangerous bet. Last one alive wins.";
            if(deck)
            {
                SetStep(0,"Follow the table card",shifty
                    ? "Each round publicly assigns 4, 6 and 8 copies to Kings, Queens and Aces. Every play claims the table’s rank. Jokers are wild."
                    : "If the table says Kings, every play claims Kings until the fresh deal. The rank stays fixed. Jokers are wild.");
                int limit = maxPlayCards == 5 ? 5 : 3;
                SetStep(1,limit == 5 ? "First Out · play 1–5" : "Classic · play 1–3","On your turn, send 1–" + limit + " cards face down. They can match or be a bluff." + (limit == 3 ? " Emptying your hand is not a win: call Liar when your turn returns." : " You can send your whole hand."));
                SetStep(2,limit == 5 ? "Empty hand? Final challenge" : "Call the last bluff",limit == 5
                    ? "Play your last card: the next player must call Liar or let you win this round. Truthful? The caller faces the risk first. Then deal again; last survivor wins the match."
                    : "Instead of playing, call the previous play. One wrong card catches the liar; all matching means you called it wrong.");
                SetStep(3,moonshine ? "The loser drinks" : "The loser pulls",moonshine
                    ? "One of your six shots is spiked. Each drink you survive leaves fewer safe shots. Get knocked out and become a ghost."
                    : "One bullet in six chambers. Each pull you survive leaves fewer safe chambers. Get knocked out and become a ghost.");
            }
            else
            {
                SetStep(0,"Build your best five","Use your 2 cards + 5 table cards. On your turn, you may swap 1 card before betting: once per hand, before/on the flop and before any all-in. Swapping keeps your turn.");
                SetStep(1,"Call to raise your risk",moonshine
                    ? "Start at 1 spiked shot out of 8. Each Call adds one. All-in bets all 8; everyone else must match or fold."
                    : "Start at 1 bullet out of 8. Each Call adds one. All-in bets all 8; everyone else must match or fold.");
                SetStep(2,"Fold carefully","A normal fold still faces your bet at the end of the hand. Coward’s fold skips that risk — once for the whole game.");
                SetStep(3,"Win the hand, skip the risk",moonshine
                    ? "The best hand is safe; losers drink with their own bet’s odds. Survive and play the next hand. Last one alive wins."
                    : "The best hand is safe; losers pull with their own bet’s odds. Survive and play the next hand. Last one alive wins.");
            }
            for(int i=0;i<4;i++) { deckArt[i].SetActive(deck); pokerArt[i].SetActive(!deck); }
            host.text = string.IsNullOrWhiteSpace(hostname) ? "Your cards stay on your phone." : "Hosted by " + hostname + "  ·  Your cards stay on your phone.";
            gameObject.SetActive(true);
        }
        public void Hide() => gameObject.SetActive(false);
        void SetStep(int i,string heading,string description) { headings[i].text=heading; descriptions[i].text=description; }

        static void BuildArt(RectTransform deck,RectTransform poker,int index)
        {
            if(index==0)
            {
                CardArt(deck,Card.King,-46,-7,-12,69); CardArt(deck,Card.Queen,0,6,0,69); CardArt(deck,Card.Ace,46,-7,12,69);
                CardArt(poker,new Card(13,3),-30,10,-10,83); CardArt(poker,new Card(14,2),30,-4,10,83);
            }
            else if(index==1)
            {
                CardArt(deck,null,-46,-7,-15,77); CardArt(deck,null,0,7,0,77); CardArt(deck,null,46,-7,15,77);
                Label(poker,"Risk","1 → 8",43,PlaceholderArt.Brass,0,27,190,75);
                for(int i=0;i<8;i++)
                {
                    var dot = Ui.Panel(poker,"Chance "+i,i==0?PlaceholderArt.HellRed:PlaceholderArt.Bone,false);
                    dot.sprite=PlaceholderArt.Circle;
                    dot.rectTransform.Place(Vector2.one*.5f,Vector2.one*.5f,new Vector2(-68+i*19,-34),new Vector2(13,13));
                }
            }
            else if(index==2)
            {
                Sticker(deck,"suspect"); CardArt(poker,null,-16,0,-18,88);
                Label(poker,"Fold","×",90,PlaceholderArt.HellRed,28,-12,110,120);
            }
            else { Sticker(deck,"taunt"); Sticker(poker,"gg"); }
        }
        static void Sticker(RectTransform parent,string id)
        {
            var image = Ui.Rect("Sticker",parent).gameObject.AddComponent<Image>(); image.rectTransform.Fill();
            image.sprite=EmotePicker.Face(id); image.preserveAspect=true; image.raycastTarget=false;
        }
        static void CardArt(RectTransform parent,Card? face,float x,float y,float rotation,float width)
        {
            var card=CardWidget.Create(parent,width);
            ((RectTransform)card.transform).anchoredPosition=new Vector2(x,y);
            card.transform.localEulerAngles=new Vector3(0,0,rotation);
            if(face.HasValue) { card.ShowFace(face.Value); card.SetReadableIndex(true); } else card.ShowBack();
            // These are instructional examples, never a private hand or input target.
            foreach(var graphic in card.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget=false;
        }
        static Text Label(Transform parent,string name,string value,int size,Color color,float x,float y,float width,float height,
            TextAnchor align=TextAnchor.MiddleCenter)
        {
            var label=Ui.Label(parent,name,value,size,color,align);
            label.supportRichText=false;
            label.rectTransform.Place(Vector2.one*.5f,Vector2.one*.5f,new Vector2(x,y),new Vector2(width,height));
            return label;
        }
    }
}
