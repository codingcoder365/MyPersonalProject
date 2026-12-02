using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LiarsDen.Presentation.Tests
{
    public sealed class CharacterArtLoadingPlayModeTests
    {
        const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
        GameObject anchor, cameraObject;
        static int Counter(string name) => (int)typeof(DirectionalCharacterArt).GetProperty(name,Static).GetValue(null);
        static Dictionary<string,Sprite> Cache => (Dictionary<string,Sprite>)typeof(DirectionalCharacterArt).GetField("cache",Static).GetValue(null);
        static HashSet<string> Missing => (HashSet<string>)typeof(DirectionalCharacterArt).GetField("missing",Static).GetValue(null);

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            if(anchor) UnityEngine.Object.Destroy(anchor);
            if(cameraObject) UnityEngine.Object.Destroy(cameraObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PublicResultExpressionEventuallyAppears_WithoutSynchronousLoadingInActorUpdate()
        {
            cameraObject=new GameObject("Reaction frame camera",typeof(Camera));
            var camera=cameraObject.GetComponent<Camera>();camera.transform.position=new Vector3(0,2,-6);
            anchor=new GameObject("Reaction actor anchor");
            var actor=CharacterView.Create(anchor.transform,Vector3.zero);actor.Setup("🦝");
            typeof(CharacterView).GetField("cam",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(actor,camera);
            var renderer=actor.transform.Find("Sprite").GetComponent<SpriteRenderer>();
            int sync=Counter("SynchronousLoads");
            actor.React(CharacterReaction.Shock,30);
            yield return Until(()=>renderer.sprite && renderer.sprite.name=="Characters/Rook/shocked0");
            Assert.That(Counter("SynchronousLoads"),Is.EqualTo(sync),"The trigger's facial reaction must never call the synchronous loader.");
            Assert.That(renderer.sprite.vertices.Length,Is.EqualTo(4));
            Assert.That(renderer.sprite.GetPhysicsShapeCount(),Is.Zero);
            Assert.That(renderer.sprite.pivot.y/renderer.sprite.rect.height,Is.EqualTo(.05f).Within(.0001f));
            actor.React(CharacterReaction.Gloat,30);
            yield return Until(()=>renderer.sprite && renderer.sprite.name=="Characters/Rook/smug0");
            Assert.That(Counter("SynchronousLoads"),Is.EqualTo(sync));
        }

        [UnityTest]
        public IEnumerator RequestsStayBounded_AbandonedRequestsDrain_AndMissingFramesAreNotRetried()
        {
            string absent="__absent_reaction_"+Guid.NewGuid().ToString("N");
            int sync=Counter("SynchronousLoads");
            // A frame changing before its load completes must not strand either request slot.
            for(int i=0;i<80;i++)
            {
                DirectionalCharacterArt.TryFrame(absent,i%8,"shocked",out _);
                Assert.That(Counter("PendingRequestCount"),Is.LessThanOrEqualTo(2));
            }
            yield return Until(()=>DirectionalCharacterArt.TryFrame("Ruby",3,"shocked",out _));
            string missingPose="Characters/"+absent+"/shocked0",missingNeutral="Characters/"+absent+"/angle0";
            yield return Until(()=>{
                DirectionalCharacterArt.TryFrame(absent,0,"shocked",out _);
                return Missing.Contains(missingPose)&&Missing.Contains(missingNeutral);
            });
            int started=Counter("AsyncRequestsStarted");
            for(int i=0;i<20;i++) Assert.That(DirectionalCharacterArt.TryFrame(absent,0,"shocked",out _),Is.False);
            Assert.That(Counter("AsyncRequestsStarted"),Is.EqualTo(started));
            Assert.That(Counter("SynchronousLoads"),Is.EqualTo(sync));
        }

        [UnityTest]
        public IEnumerator WarmupCoversOnlyTheSelectedDirection_AndCachedReactionsAllocateNoNewRequests()
        {
            string prefix="Characters/Ruby/";
            var before=new HashSet<string>(Cache.Keys.Where(k=>k.StartsWith(prefix,StringComparison.Ordinal)));
            int sync=Counter("SynchronousLoads");
            yield return Until(()=>DirectionalCharacterArt.WarmDirection("Ruby",3));
            string[] poses={"angle","blink","worried","shocked","smug"};
            var expected=new HashSet<string>(poses.Select(p=>prefix+p+3));
            var added=Cache.Keys.Where(k=>k.StartsWith(prefix,StringComparison.Ordinal)&&!before.Contains(k)).ToArray();
            Assert.That(added.Length,Is.LessThanOrEqualTo(5));
            Assert.That(added.All(expected.Contains),Is.True,"Do not preload other directions or the whole cast.");
            int started=Counter("AsyncRequestsStarted");
            foreach(string pose in poses)
            {
                Assert.That(DirectionalCharacterArt.TryFrame("Ruby",3,pose,out var sprite),Is.True,pose);
                Assert.That(sprite.vertices.Length,Is.EqualTo(4));
                Assert.That(sprite.GetPhysicsShapeCount(),Is.Zero);
                Assert.That(DirectionalCharacterArt.Frame("Ruby",3,pose),Is.SameAs(sprite),"Existing immediate callers share the finished cache.");
            }
            Assert.That(Counter("AsyncRequestsStarted"),Is.EqualTo(started));
            Assert.That(Counter("SynchronousLoads"),Is.EqualTo(sync));
        }

        static IEnumerator Until(Func<bool> ready)
        {
            double end=Time.realtimeSinceStartupAsDouble+12;
            while(!ready()&&Time.realtimeSinceStartupAsDouble<end)
            {
                Assert.That(Counter("PendingRequestCount"),Is.LessThanOrEqualTo(2));
                yield return null;
            }
            Assert.That(ready(),Is.True,"Bounded frame requests must eventually complete, even after their original caller changes pose.");
        }
    }
}