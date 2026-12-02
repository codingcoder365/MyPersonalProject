using UnityEngine;

namespace LiarsDen.Presentation
{
    public enum CharacterReaction { Idle, Play, Accuse, Nervous, Caught, Gloat, Relief, Shock, Win, Fold }

    /// <summary>Directional Blender actor. Reactions consume public events, never private hands.</summary>
    public sealed class CharacterView : MonoBehaviour
    {
        SpriteRenderer sprite;
        Transform visual;
        readonly SpriteRenderer[] accents = new SpriteRenderer[3];
        Camera cam;
        CameraDirector cameraDirector;
        DirectionalCharacterArt.Guest guest;
        bool directional;
        float seed, ghostT, shakeT, blinkAt, blinkUntil, reactionTime, reactionDuration, speechTime, activeLean, foldLean, attention;
        float reactionDelay, reactionStrength = 1, tension, tensionTarget, heldBreath, spinAge;
        bool holdTarget;
        bool publicTurn;
        float mannerismWait, mannerismAge = -1;
        int mannerismCount;
        Vector3? watchPoint;
        int direction;
        int drawnDirection, warmedDirection = -1;
        string drawnExpression;
        CharacterReaction reaction;
        public bool Active { get; set; }
        public bool Shaking { get; set; }
        public bool Ghost { get; set; }
        public bool Folded { get; set; }
        public CharacterReaction Reaction => reactionTime > 0 && reactionDelay <= 0 ? reaction : CharacterReaction.Idle;
        public float ReactionProgress => reactionDuration > 0 ? Mathf.Clamp01(1 - reactionTime / reactionDuration) : 1;
        public float Tension => tension;
        public bool HoldingBreath => heldBreath > .5f;
        public bool MannerismPlaying => publicTurn && mannerismAge >= 0;
        public string CharacterId => guest?.Id;
        public string Expression { get; private set; } = "angle";
        public Vector3 Head => transform.position + Vector3.up * (1.18f + ghostT * .55f);
        public Vector3 Chest => transform.position + Vector3.up * .6f;
        public Vector3 HandPosition => visual ? visual.TransformPoint(new Vector3(0, .64f, -.085f)) : Chest;
        public Vector3 TableSpot { get; private set; }
        public void PlaceSeat(Vector3 worldPosition, Vector3 tableSpot)
        { transform.position = worldPosition; TableSpot = tableSpot; }

        public static CharacterView Create(Transform anchor, Vector3 tableSpot)
        {
            var go = new GameObject("Character"); go.transform.SetParent(anchor, false);
            var view = go.AddComponent<CharacterView>();
            view.visual = new GameObject("Sprite").transform; view.visual.SetParent(go.transform, false);
            view.sprite = view.visual.gameObject.AddComponent<SpriteRenderer>();
            view.TableSpot = tableSpot; view.seed = Random.value * 10;
            for (int i=0;i<view.accents.Length;i++)
            {
                var mark = new GameObject("Reaction accent"); mark.transform.SetParent(view.visual, false);
                var sr = mark.AddComponent<SpriteRenderer>(); sr.sprite=PlaceholderArt.Circle;
                sr.sortingOrder=1; sr.enabled=false; view.accents[i]=sr;
            }
            return view;
        }

        public void Setup(string emoji)
        {
            guest = DirectionalCharacterArt.ForEmoji(emoji);
            var frame=DirectionalCharacterArt.Frame(guest.Id,0);
            directional=frame!=null; sprite.sprite=frame?frame:PlaceholderArt.Character(emoji);
            direction=0; blinkAt=Time.time+1.6f+seed*.31f;
            Active=Shaking=Ghost=Folded=false;
            ghostT=shakeT=activeLean=foldLean=reactionTime=speechTime=0;
            tension=tensionTarget=heldBreath=spinAge=reactionDelay=attention=blinkUntil=0;
            holdTarget=false; reactionStrength=1;
            ResetMannerisms();
            reaction=CharacterReaction.Idle; watchPoint=null; Expression="angle";
            drawnDirection=0;drawnExpression="angle";
            warmedDirection=DirectionalCharacterArt.WarmDirection(guest.Id,0)?0:-1;
            foreach(var accent in accents) accent.enabled=false;
            gameObject.SetActive(true);
        }

        public void React(CharacterReaction value, float duration = 1.5f, float delay = 0, float strength = 1)
        {
            reaction=value;
            reactionTime=reactionDuration=Mathf.Max(.15f,duration);
            reactionDelay=Mathf.Max(0,delay);
            reactionStrength=Mathf.Clamp01(strength);
        }
        /// <summary>The shared public danger changes posture, never the honesty of a private hand.</summary>
        public void SetTension(float danger, bool holdBreath)
        { tensionTarget=Mathf.Clamp01(danger); holdTarget=holdBreath; }
        public void Speak() => speechTime=1.8f;
        public void Watch(Vector3? point) => watchPoint=point;
        public void Flinch() => React(CharacterReaction.Caught,.9f);

        public void SetPublicTurn(bool eligible)
        {
            if (publicTurn == eligible) return;
            publicTurn = eligible;
            mannerismAge = -1;
            mannerismWait = eligible ? CharacterMannerisms.StartDelay(mannerismCount) : 0;
        }

        public void ResetMannerisms()
        { publicTurn = false; mannerismAge = -1; mannerismWait = 0; mannerismCount = 0; }

        CharacterMannerisms.Pose Mannerism(float dt, CharacterReaction mood)
        {
            if (!publicTurn || Ghost || Folded || Shaking || holdTarget || mood != CharacterReaction.Idle)
            { mannerismAge = -1; if (publicTurn) mannerismWait = Mathf.Max(mannerismWait, .28f); return default; }
            if (mannerismAge >= 0)
            {
                mannerismAge += dt;
                if (mannerismAge >= CharacterMannerisms.Duration)
                { mannerismAge = -1; mannerismWait = 5.2f + (mannerismCount % 3) * .55f; }
            }
            else
            {
                mannerismWait -= dt;
                if (mannerismWait <= 0) { mannerismAge = 0; mannerismCount++; }
            }
            return mannerismAge >= 0 ? CharacterMannerisms.Sample(guest.Id, mannerismAge / CharacterMannerisms.Duration, mannerismCount) : default;
        }

        void Update()
        {
            if (!cam)
            {
                cam=Camera.main;
                if (cam) cameraDirector=cam.GetComponent<CameraDirector>();
            }
            if (guest==null) return;
            float dt=Mathf.Min(Time.deltaTime,.05f), t=(Time.time+seed)*guest.Tempo;
            ghostT=Mathf.MoveTowards(ghostT,Ghost?1:0,dt*.8f);
            shakeT=Mathf.MoveTowards(shakeT,Shaking?1:0,dt*5);
            tension=Mathf.Lerp(tension,tensionTarget,1-Mathf.Exp(-dt*2.5f));
            heldBreath=Mathf.Lerp(heldBreath,holdTarget?1:0,1-Mathf.Exp(-dt*(holdTarget?5:2.8f)));
            spinAge=Shaking?spinAge+dt:0;
            float delayStep=Mathf.Min(reactionDelay,dt);
            reactionDelay-=delayStep;
            reactionTime=Mathf.Max(0,reactionTime-(dt-delayStep)); speechTime=Mathf.Max(0,speechTime-dt);
            activeLean=Mathf.Lerp(activeLean,Active?1:0,1-Mathf.Exp(-dt*5));
            foldLean=Mathf.Lerp(foldLean,Folded&&!Ghost?1:0,1-Mathf.Exp(-dt*4));
            float age=reactionDelay>0?0:reactionDuration-reactionTime;
            var mood=Reaction;
            var mannerism = Mannerism(dt, mood);
            bool proud=mood==CharacterReaction.Play||mood==CharacterReaction.Gloat||mood==CharacterReaction.Win;
            bool startled=mood==CharacterReaction.Caught||mood==CharacterReaction.Shock;
            bool anxious=Shaking||mood==CharacterReaction.Nervous;
            float quiet=Mathf.Lerp(1,.48f,tension)*Mathf.Lerp(1,.20f,heldBreath);
            float recovery=Mathf.SmoothStep(0,1,reactionTime/.45f);
            float pose=mood==CharacterReaction.Idle?0:Mathf.SmoothStep(0,1,age/.18f)*recovery*reactionStrength;
            float anticipation=mood==CharacterReaction.Idle?0:Mathf.Sin(Mathf.Clamp01(age/.14f)*Mathf.PI)*reactionStrength;
            float payoff=mood==CharacterReaction.Idle?0:Mathf.Sin(Mathf.Clamp01((age-.10f)/.30f)*Mathf.PI)*reactionStrength;
            float nod=speechTime>0?Mathf.Sin(t*11)*.006f*Mathf.Min(speechTime*3,1)*Mathf.Lerp(1,.5f,heldBreath):0;
            float glance=watchPoint.HasValue?Mathf.Clamp((watchPoint.Value.x-transform.position.x)*.35f,-1,1):0;
            attention=Mathf.Lerp(attention,glance,1-Mathf.Exp(-dt*3));
            float bob=Mathf.Sin(t*1.8f)*.007f*quiet, sway=Mathf.Sin(t*1.15f)*.004f*guest.Swagger*quiet;
            float tremor=Mathf.Clamp01((spinAge-.55f)/1.1f);
            float shake=(Mathf.PerlinNoise(t*22,seed)-.5f)*.034f*shakeT*tremor;
            float pride=proud?pose*(mood==CharacterReaction.Win?.035f:.018f)+payoff*.014f:0;
            float recoil=startled?-payoff*.035f:0;
            float claim=mood==CharacterReaction.Accuse?pose*.022f+payoff*.018f:0;
            float relief=mood==CharacterReaction.Relief?-pose*.020f:0;
            float shoulders=anxious?pose*.014f:0;
            float floatUp=ghostT*(.55f+Mathf.Sin(t*1.7f)*.06f);
            visual.localPosition=new Vector3(sway+shake+attention*.018f,bob+nod+activeLean*.028f-foldLean*.05f+pride+shoulders+relief-anticipation*.009f+floatUp,0);
            visual.localScale=new Vector3(1+anticipation*.008f-payoff*.005f,1+Mathf.Sin(t*1.8f+1)*.004f*quiet-anticipation*.012f+payoff*.009f+claim*.25f,1);
            visual.localRotation=Quaternion.Euler(0,0,Mathf.Sin(t*1.2f)*.25f*quiet+attention*-1.2f+foldLean*2.5f+recoil*65+claim*35-(proud?pose*.9f:0));
            visual.localPosition += mannerism.Offset;
            visual.localScale += new Vector3(mannerism.Width, mannerism.Height, 0);
            visual.localRotation *= Quaternion.Euler(0, 0, mannerism.Roll);
            var tint=Color.Lerp(Folded?new Color(.7f,.7f,.73f):Color.white,new Color(.76f,.9f,1),ghostT);
            tint.a=Mathf.Lerp(1,.42f,ghostT); sprite.color=tint;
            if(Time.time>=blinkAt)
            {
                blinkUntil=Time.time+.13f;
                blinkAt=Time.time+(2.8f+Mathf.Repeat(seed+Time.time*.37f,2.8f))/guest.Tempo;
            }
            Expression=anxious?"worried":startled?"shocked":proud||mood==CharacterReaction.Accuse?"smug":
                mood==CharacterReaction.Relief?(age<.6f?"blink":"smug"):
                Ghost||Folded||Time.time<blinkUntil?"blink":"angle";
            if (!string.IsNullOrEmpty(mannerism.Expression)) Expression = mannerism.Expression;
            if(cam)
            {
                var dir=transform.position-cam.transform.position;dir.y=0;
                if(dir.sqrMagnitude>.001f)transform.rotation=Quaternion.LookRotation(dir);
                if(directional)
                {
                    float azimuth=cameraDirector?cameraDirector.CharacterAzimuth:0;
                    if(Mathf.Abs(Mathf.DeltaAngle(direction*45,azimuth))>26)direction=DirectionalCharacterArt.Direction(azimuth);
                    if(warmedDirection!=direction || direction!=drawnDirection || Expression!=drawnExpression)
                    {
                        PlayerDiagnostics.Mark(PlayerWorkStage.CharacterArt);
                        try
                        {
                            if((direction!=drawnDirection||Expression!=drawnExpression) &&
                                DirectionalCharacterArt.TryFrame(guest.Id,direction,Expression,out var frame))
                            {
                                sprite.sprite=frame;
                                drawnDirection=direction;drawnExpression=Expression;
                            }
                            if(warmedDirection!=direction && DirectionalCharacterArt.WarmDirection(guest.Id,direction)) warmedDirection=direction;
                        }
                        finally { PlayerDiagnostics.Mark(PlayerWorkStage.Idle); }
                    }
                }
            }
            for(int i=0;i<accents.Length;i++)
            {
                bool sweat=anxious&&Shaking&&spinAge>.65f&&i==0;
                bool glint=(mood==CharacterReaction.Gloat||mood==CharacterReaction.Win)&&age>.14f&&age<.70f&&i<2;
                var mark=accents[i]; mark.enabled=!Ghost&&(sweat||glint);
                if(!mark.enabled)continue;
                float phase=sweat?Mathf.Repeat((spinAge-.65f)*.65f,1):Mathf.Clamp01((age-.14f-i*.07f)/.42f);
                float side=i%2==0?1:-1;
                mark.transform.localPosition=new Vector3(side*(.36f+phase*.05f),1.42f+(sweat?-phase*.20f:phase*.10f),-.025f);
                mark.transform.localScale=sweat?new Vector3(.018f,.035f,1):new Vector3(.022f,.022f,1);
                var color=sweat?new Color(.4f,.84f,.9f):PlaceholderArt.Brass;
                color.a=Mathf.Sin(phase*Mathf.PI)*.65f*(sweat?1:reactionStrength); mark.color=color;
            }
        }
    }
}
