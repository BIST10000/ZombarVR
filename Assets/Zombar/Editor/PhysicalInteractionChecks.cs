using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Zombar;

namespace ZombarEditor
{
    public static class PhysicalInteractionChecks
    {
        private static void Check(bool condition,string message) { if(!condition) throw new Exception("PHYSICAL CHECK FAILED: "+message); }
        private static void CheckDonor(PhysicalBar bar, BarHand hand)
        {
            var donor = bar.GetComponent<DonorParts>();
            var head = bar.helper.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head);
            var eye = BarProp.All.First(p => p.kind == PropKind.HelperEye);
            var arm = BarProp.All.First(p => p.kind == PropKind.HelperArm);
            var pose = head.localRotation;
            var socket = head.InverseTransformPoint(eye.transform.position);
            head.localRotation *= Quaternion.Euler(0, 30, 0);
            donor.SendMessage("LateUpdate");
            Check(Vector3.Distance(eye.transform.position, head.TransformPoint(socket)) < .001f, "eye follows head rotation");
            head.localRotation = pose;
            donor.SendMessage("LateUpdate");

            var skins = bar.helper.GetComponentsInChildren<SkinnedMeshRenderer>();
            var original = skins.Select(r => r.sharedMesh).ToArray();
            hand.transform.position = arm.home;
            Check(arm.Grab(hand), "donor wrist can be gripped");
            arm.transform.position += Vector3.forward * .28f;
            bar.SendMessage("Update");
            var item = hand.Held;
            Check(item && item.kind == PropKind.DonorArm, "detached arm stays in the hand");
            Check(item.GetComponentsInChildren<MeshFilter>().Any(f => f.sharedMesh.GetIndexCount(0) > 0),
                "detached arm contains donor geometry");
            Check(skins.Where((r,i) => r.sharedMesh != original[i]).Any(), "donor mesh changes while arm is absent");
            arm.readyAt = Time.time;
            var regrow = (System.Collections.IEnumerator)typeof(PhysicalBar).GetMethod("Regrow",
                BindingFlags.Instance | BindingFlags.NonPublic).Invoke(bar, new object[]{arm});
            regrow.MoveNext();
            Check(skins.Select(r => r.sharedMesh).SequenceEqual(original), "regeneration restores original donor mesh");
            item.Release(Vector3.zero);
            int stock = BarProp.All.Count(p => p.kind == PropKind.Flesh);
            item.transform.position = GameObject.Find("Поднос ингредиентов").transform.position + Vector3.up*.08f;
            bar.SendMessage("Update");
            int portions = BarProp.All.Count(p => p.kind == PropKind.Flesh) - stock;
            Check(!item.gameObject.activeSelf && portions >= 1 && portions <= 2, "tray exchanges one arm for one or two portions");
        }
        public static string Run()
        {
            var bar=PhysicalBar.Instance;
            var game=ZombieBarGame.Instance;
            var shaker=bar.shaker;
            var glass=BarProp.All.First(p=>p.kind==PropKind.Glass);
            var handObject=new GameObject("Test hand");
            var hand=handObject.AddComponent<BarHand>();
            hand.enabled=false;
            try
            {
                CheckDonor(bar, hand);
                Check(shaker.Grab(hand),"object can be gripped");
                Check(!shaker.Grab(hand),"held object cannot be acquired twice");
                shaker.Release(new Vector3(1,0,0));
                Check(!shaker.IsHeld && !shaker.Body.isKinematic && shaker.Body.linearVelocity.x>.9f,"release restores physics and throw velocity");
                shaker.ResetHome();
                Check(bar.AddIngredient(shaker,PropKind.Eye),"eye enters shaker");
                Check(bar.AddIngredient(shaker,PropKind.BloodBottle),"blood enters shaker");
                shaker.Grab(hand);
                for(int i=0;i<8;i++) shaker.SampleShake(Vector3.up * .2f, 10+i*.2f);
                Check(shaker.recipe==-1 && shaker.mixed==0,"slow motion does not mix a drink");
                for(int i=0;i<5;i++) shaker.SampleShake(Vector3.up * (i%2==0?2:-2), 20+i*.2f);
                Check(shaker.recipe==-1 && shaker.mixed==4,"four reversals are insufficient");
                shaker.SampleShake(Vector3.down * 2,21.2f);
                Check(shaker.recipe==0 && shaker.mixed==5,"five physical reversals resolve Blood Flip");
                shaker.Release(Vector3.zero);
                Check(bar.TransferDrink(shaker,glass) && glass.recipe==0 && shaker.recipe==-1,"drink transfers once to glass");
                Check(!bar.TransferDrink(shaker,glass),"empty shaker cannot duplicate drinks");
                var liquid = glass.GetComponentsInChildren<Renderer>().Single(renderer => renderer.name.EndsWith("Liquid", StringComparison.Ordinal));
                Check(liquid.enabled, "a full glass shows liquid");
                glass.transform.position = glass.home + Vector3.down * 8f;
                typeof(BarProp).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(glass, null);
                Check(glass.recipe == -1 && !liquid.enabled, "a glass reset by falling becomes visibly empty");
                shaker.eyes=2;shaker.blood=0;shaker.flesh=0;
                Check(!bar.FinishMix(shaker),"invalid recipe rejected");
                shaker.ResetHome();

                for (int index = 0; index < CocktailRecipes.Names.Length; index++)
                {
                    shaker.ResetHome(); glass.ResetHome();
                    var portions = CocktailRecipes.Portions[index];
                    for (int n=0; n<portions.x; n++) Check(bar.AddIngredient(shaker,PropKind.BloodBottle), "blood portion");
                    for (int n=0; n<portions.y; n++) Check(bar.AddIngredient(shaker,PropKind.Eye), "eye portion");
                    for (int n=0; n<portions.z; n++) Check(bar.AddIngredient(shaker,PropKind.Flesh), "flesh portion");
                    if (CocktailRecipes.Extra(index) is PropKind extra) Check(bar.AddIngredient(shaker,extra),"special ingredient");
                    var motor = bar.GetComponent<BarMixer>();
                    if (index == 0)
                    {
                        var handsField = typeof(BarMixer).GetField("hands", BindingFlags.Instance | BindingFlags.NonPublic);
                        var originalHands = handsField.GetValue(motor);
                        handObject.transform.position = BarMixer.ButtonPosition;
                        try
                        {
                            handsField.SetValue(motor, new[] { hand });
                            typeof(BarMixer).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(motor, null);
                            Check(!motor.Running, "an inactive hand cannot press the mixer button");
                        }
                        finally { handsField.SetValue(motor, originalHands); }
                    }
                    Check(motor.Press(), "mixer starts for recipe " + index);
                    typeof(BarMixer).GetField("finishesAt",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(motor,Time.time - .01f);
                    typeof(BarMixer).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(motor,null);
                    Check(shaker.recipe == index, "motor resolves recipe " + index);
                    Check(bar.TransferDrink(shaker,glass) && glass.recipe == index, "transfer " + index);
                }
                shaker.ResetHome(); glass.ResetHome();
                var intake = shaker.transform.position + Vector3.up * .25f;
                foreach (var kind in new[] { PropKind.Eye, PropKind.Flesh })
                {
                    var ingredient = PhysicalBar.MakeProp(kind, intake + Vector3.right);
                    var shape = ingredient.GetComponent<BoxCollider>();
                    float expected = kind == PropKind.Eye ? .030f : .065f;
                    Check(Mathf.Abs(shape.size.x - expected) < .002f, "ingredient width and collision " + kind);
                    ingredient.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(ingredient.gameObject);
                }
                bar.SpawnIngredient(PropKind.Eye, intake);
                typeof(PhysicalBar).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(bar,null);
                Check(shaker.eyes == 1, "released eye enters visible intake through runtime Update");
                var bottle = BarProp.All.First(p => p.kind == PropKind.BloodBottle);
                bottle.Grab(hand);
                bottle.transform.rotation = Quaternion.identity;
                bottle.transform.position = intake + Vector3.right * .12f - Vector3.up * .1f;
                Physics.SyncTransforms();
                typeof(PhysicalBar).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(bar,null);
                Check(shaker.blood == 1 && shaker.eyes == 1, "upright blood bottle adds one dose beside cup");
                typeof(PhysicalBar).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(bar,null);
                Check(shaker.blood == 1, "holding bottle in range cannot double dose");
                bottle.transform.position += Vector3.right * .5f;
                Physics.SyncTransforms();
                typeof(PhysicalBar).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(bar,null);
                bottle.transform.position -= Vector3.right * .5f;
                Physics.SyncTransforms();
                typeof(PhysicalBar).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(bar,null);
                Check(shaker.blood == 2, "second approach dispenses second portion");
                shaker.blood = 1;
                foreach (string oldName in new[] {"Кровавый флип","Гнилой сауэр","Глазной хайбол"})
                    Check(GameObject.Find("Ингредиент · " + oldName) == null,"obsolete menu sphere removed");
                bottle.ResetHome();
                var mixer = bar.GetComponent<BarMixer>();
                Check(mixer.Press(), "button starts motor");
                Check(!shaker.Grab(hand), "cup locked while motor runs");
                typeof(BarMixer).GetField("finishesAt",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(mixer,Time.time - .01f);
                typeof(BarMixer).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(mixer,null);
                Check(shaker.recipe == 0, "motor prepares first order");
                var tick = typeof(PhysicalBar).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic);
                glass.Grab(hand);
                glass.transform.position = shaker.transform.position + Vector3.right;
                Physics.SyncTransforms();
                tick.Invoke(bar,null);
                Check(glass.recipe == -1 && shaker.recipe == 0, "distant glass stays empty");
                glass.transform.position = shaker.transform.position + Vector3.right * .12f;
                Physics.SyncTransforms();
                tick.Invoke(bar,null);
                Check(glass.recipe == 0 && shaker.recipe == -1, "held glass fills from upright stationary cup");
                glass.ResetHome();
                shaker.recipe = 1;
                shaker.Grab(hand);
                shaker.transform.position = glass.transform.position + Vector3.right * .12f;
                Physics.SyncTransforms();
                tick.Invoke(bar,null);
                Check(glass.recipe == 1 && shaker.recipe == -1, "held upright cup fills stationary glass");
                glass.ResetHome();
                shaker.ResetHome();
                shaker.recipe = 0;
                shaker.Grab(hand);
                shaker.transform.rotation = Quaternion.Euler(0,0,115);
                shaker.transform.position = glass.transform.position + Vector3.up * .3f - shaker.transform.up * .25f;
                typeof(PhysicalBar).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(bar,null);
                Check(glass.recipe == 0 && shaker.recipe == -1, "held tilted shaker decants into glass");
                shaker.ResetHome();
                shaker.eyes = 2;
                shaker.Grab(hand);
                shaker.transform.rotation = Quaternion.Euler(0,0,115);
                shaker.transform.position = new Vector3(1.35f,1.35f,-.45f) - shaker.transform.up * .25f;
                typeof(PhysicalBar).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(bar,null);
                Check(shaker.eyes == 0 && shaker.recipe == -1, "invalid mixture discarded by pouring over sink");
                shaker.ResetHome();
                var room = GameObject.Find("Bar enclosure");
                var incoming = PhysicalPatron.All.First(p => p.giant);
                Check(incoming.Approaching && incoming.transform.position.z > 1, "titan enters from the hall");
                Check(incoming.GetComponent<CapsuleCollider>().enabled, "visitor has solid body");
                foreach (var prop in BarProp.All)
                    Check(prop.GetComponentsInChildren<Collider>().Any(c => c.enabled && !c.isTrigger), "solid prop " + prop.kind);
                Check(room != null && room.GetComponentsInChildren<BoxCollider>().Length == 5, "solid room envelope");
                Check(Physics.Raycast(new Vector3(0,1,-2),Vector3.back,3,~0,QueryTriggerInteraction.Ignore), "rear wall blocks exit");
                Check(Physics.Raycast(new Vector3(-5,1,-2),Vector3.left,3,~0,QueryTriggerInteraction.Ignore), "left wall blocks exit");
                Check(Physics.Raycast(new Vector3(5,1,-2),Vector3.right,3,~0,QueryTriggerInteraction.Ignore), "right wall blocks exit");
                Check(Physics.Raycast(new Vector3(0,1,5),Vector3.forward,3,~0,QueryTriggerInteraction.Ignore), "front wall blocks exit");

                const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var patrons=(System.Collections.IList)typeof(ZombieBarGame).GetField("patrons",flags).GetValue(game);
                var first=patrons[0];
                var type=first.GetType();
                string recipe=(string)type.GetField("recipe").GetValue(first);
                string id=(string)type.GetField("id").GetValue(first);
                var physical=PhysicalPatron.All.First(p=>p.id==id);
                physical.transform.position=(Vector3)typeof(PhysicalPatron).GetField("destination",flags).GetValue(physical);
                typeof(PhysicalPatron).GetMethod("Update",flags).Invoke(physical,null);
                glass.recipe=Array.IndexOf(PhysicalBar.Recipes,recipe);
                glass.quality=65;
                glass.transform.position=physical.ReceivePosition;
                typeof(PhysicalBar).GetMethod("Update",flags).Invoke(bar,null);
                Check(patrons.Count==1 && glass.recipe==-1,"physical glass contact serves correct client and consumes drink");
                Physics.SyncTransforms();
                Check(Vector3.Distance(glass.transform.position,glass.home)<.001f &&
                    Vector3.Distance(glass.Body.position,glass.home)<.001f,"served glass returns home through physics sync");
                Check(physical.Dining && physical.order == -1,"served guest leaves queue with drink");
                int money=(int)typeof(ZombieBarGame).GetField("money",flags).GetValue(game);
                typeof(PhysicalBar).GetMethod("Update",flags).Invoke(bar,null);
                Check((int)typeof(ZombieBarGame).GetField("money",flags).GetValue(game)==money,"handoff cannot pay twice");
                Check(PhysicalPatron.All.Any(p=>p.GetComponentInChildren<SkinnedMeshRenderer>()!=null),"characters are rigged meshes");
                return "Eleven recipes, visible intake, solid enclosure, grip exclusivity, throw physics, decanting, invalid mixture and one-time handoff";
            }
            finally
            {
                shaker.ResetHome();glass.ResetHome();
                UnityEngine.Object.Destroy(handObject);
                game.RestartRound();
            }
        }
    }
}

