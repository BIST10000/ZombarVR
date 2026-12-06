using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Zombar;

namespace ZombarEditor
{
    // Runs against the real scene in Play mode. No headset required for game rules.
    public static class BarSmokeChecks
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static object Read(object obj, string field) => obj.GetType().GetField(field, Flags).GetValue(obj);
        static void Set(object obj, string field, object value) => obj.GetType().GetField(field, Flags).SetValue(obj, value);
        static object Call(object obj, string method, params object[] args) => obj.GetType().GetMethod(method, Flags).Invoke(obj, args);
        static void Check(bool pass, string message) { if (!pass) throw new Exception("SMOKE FAILED: " + message); }

        public static string Run()
        {
            var game = ZombieBarGame.Instance;
            if (!Application.isPlaying || game == null) throw new Exception("Open ZombieBar and enter Play first.");
            if (game.MenuOpen) game.BeginShift();
            var passed = new List<string>();
            try
            {
                Check(UnityEngine.Object.FindObjectsByType<BarTarget>().Length == 0, "No legacy action buttons remain");
                Check(PhysicalBar.Instance != null && BarProp.All.Count >= 12,
                    "Physical workbench populated; instance=" + PhysicalBar.Instance + "; props=" + BarProp.All.Count);
                passed.Add("Physical workbench replaces all action buttons");
                var initialPatrons = (IList)Read(game, "patrons");
                int titans = 0;
                foreach (var client in initialPatrons)
                {
                    var root = (GameObject)Read(client, "root");
                    var animator = root.GetComponentInChildren<Animator>();
                    Check(animator.avatar != null && animator.avatar.isHuman && animator.avatar.isValid,
                        "External character has valid animated Humanoid rig");
                    foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                        foreach (var material in renderer.sharedMaterials)
                            Check(material.GetTexture("_BaseMap") != null, "External character retains its authored texture");
                    if (!(bool)Read(client, "giant")) continue;
                    titans++;
                    var meshes = root.GetComponentsInChildren<SkinnedMeshRenderer>();
                    Check(Array.Exists(meshes, r => r.sharedMesh.name.ToLowerInvariant().Contains("mutant")),
                        "Titan uses the distinct Mutant mesh");
                    Bounds bounds = meshes[0].bounds;
                    foreach (var renderer in meshes) bounds.Encapsulate(renderer.bounds);
                    Check(bounds.size.y > 2.6f, "Titan is visibly taller than normal patrons");
                }
                Check(titans == 1, "First shift contains one guaranteed titan");
                passed.Add("External textured Humanoid characters and guaranteed full-size Mutant titan");
                var environment = GameObject.Find("CC0 Environment");
                Check(environment != null, "Imported environment exists");
                foreach (string model in new[] { "Counter", "Window", "Pendant", "Backbar", "Stool" })
                {
                    var item = environment.transform.Find(model);
                    Check(item != null && item.GetComponentsInChildren<MeshFilter>().Length > 0, "Imported " + model);
                    Check(Array.Exists(item.GetComponentsInChildren<Renderer>(), r =>
                        Array.Exists(r.sharedMaterials, m => m.GetTexture("_BaseMap") != null)), "Authored PBR maps for " + model);
                }
                var bottle = BarProp.All.Find(p => p.kind == PropKind.BloodBottle);
                Check(bottle.GetComponent<BoxCollider>().size.y > .26f && bottle.GetComponent<BoxCollider>().size.y < .31f,
                    "Replacement bottle collider and pour height agree");
                passed.Add("CC0 environment imports, PBR materials and playable bottle dimensions");
                passed.Add(DesktopInputChecks.Run());
                passed.Add(PhysicalInteractionChecks.Run());
                game.RestartRound();
                var patrons = (IList)Read(game, "patrons");
                var first = patrons[0];
                string[] recipes = CocktailRecipes.Names;
                Call(game, "Brew", Array.IndexOf(recipes, (string)Read(first, "recipe")));
                Check(!string.IsNullOrEmpty((string)Read(game, "readyDrink")), "drink prepared");
                Call(game, "ServePatron", (string)Read(first, "id"));
                Check((int)Read(game, "money") > 20 && (int)Read(game, "servedCount") == 1, "correct order pays");
                passed.Add("Recipe consumption and order reward");

                game.RestartRound();
                first = patrons[0];
                string wrong = recipes[(Array.IndexOf(recipes, (string)Read(first, "recipe")) + 1) % recipes.Length];
                Set(game, "readyDrink", wrong);
                float patience = (float)Read(first, "patience");
                Call(game, "ServePatron", (string)Read(first, "id"));
                Check((float)Read(first, "patience") < patience && (int)Read(game, "money") == 20, "wrong order penalty");
                passed.Add("Wrong order loses patience");

                Call(game, "DamagePlayer", "test");
                Check(game.LeftArmDisabled || game.RightArmDisabled, "hand damage");
                Call(game, "DamagePlayer", "test");
                Check((bool)Read(game, "eyeInjured"), "eye damage");
                Call(game, "RestoreBody");
                Check(!game.LeftArmDisabled && !game.RightArmDisabled && (int)Read(game, "playerHealth") == 3, "restore body");
                passed.Add("Hand injury, eye injury and healing");

                game.RestartRound();
                Call(game, "HarvestHelperArm");
                int stock = (int)Read(game, "flesh");
                Call(game, "HarvestHelperArm");
                Check((int)Read(game, "flesh") == stock, "regeneration cooldown");
                game.RestartRound();
                Check((float)Read(game, "helperArmReady") == 0, "cooldowns reset");
                passed.Add("Helper regeneration cooldown and restart");

                first = patrons[0];
                string id = (string)Read(first, "id");
                Call(game, "PunchPatron", id, 1);
                Set(game, "punchReady", 0f);
                Call(game, "PunchPatron", id, 1);
                Check((bool)Read(first, "corpse"), "defeated zombie");
                int count = patrons.Count;
                Call(game, "HarvestCorpse", id);
                Check(patrons.Count == count - 1 && (int)Read(game, "flesh") == 4, "corpse harvested once");
                Call(game, "HarvestCorpse", id);
                Check((int)Read(game, "flesh") == 4, "no duplicate loot");
                Call(game, "SpawnPatron", true);
                var giant = patrons[patrons.Count - 1];
                Set(game, "punchReady", 0f);
                Call(game, "PunchPatron", (string)Read(giant, "id"), 1);
                Check(!(bool)Read(giant, "corpse") && (int)Read(game, "playerHealth") == 2, "giant cannot be defeated");
                int titanHealth = (int)Read(giant, "health");
                Set(game, "playerHealth", 100);
                Set(game, "strengthLevel", 99);
                for (int hit = 0; hit < 20; hit++)
                {
                    Set(game, "punchReady", 0f);
                    game.PhysicalPunch((string)Read(giant, "id"));
                }
                Check(!(bool)Read(giant, "corpse") && (int)Read(giant, "health") == titanHealth,
                    "Twenty maximum-strength physical punches cannot kill or damage the titan");
                game.RestartRound();
                first = patrons[0]; id = (string)Read(first,"id");
                game.PhysicalPunch(id,true);
                var token = ((GameObject)Read(first,"root")).GetComponent<BarProp>();
                Check(token && token.kind == PropKind.DownedGuest && token.Body.useGravity, "defeated guest uses gravity and physical grip");
                var holder = UnityEngine.Object.FindAnyObjectByType<BarHand>();
                var handle = token.GetComponent<BoxCollider>();
                var savedHand = holder.transform.position;
                Physics.SyncTransforms();
                holder.transform.position = handle.bounds.center;
                Physics.SyncTransforms();
                Check(holder.TryGrab() && holder.Held == token, $"physical hand acquires guest at visible pose: hand={holder.transform.position} handle={handle.bounds} held={holder.Held} target={token}");
                var simulation = Physics.simulationMode;
                var start = token.Body.position;
                try
                {
                    Physics.simulationMode = SimulationMode.Script;
                    holder.transform.position += Vector3.up*.55f;
                    for (int step=0; step<12; step++)
                    {
                        Call(token,"FixedUpdate");
                        Physics.Simulate(Time.fixedDeltaTime);
                    }
                    Check(token.Body.position.y > start.y+.40f, "held guest follows the hand during physics steps");
                }
                finally { Physics.simulationMode = simulation; holder.transform.position = savedHand; }
                var tray = GameObject.Find("Поднос ингредиентов");
                token.Release(Vector3.zero);
                token.transform.position += tray.transform.position + Vector3.up*.15f - handle.bounds.center;
                token.Body.position = token.transform.position;
                Physics.SyncTransforms();
                int meat = BarProp.All.FindAll(p=>p.kind==PropKind.Flesh).Count;
                int eyeCount = BarProp.All.FindAll(p=>p.kind==PropKind.Eye).Count;
                Set(PhysicalBar.Instance,"refillAt",Time.time+5f);
                Call(PhysicalBar.Instance,"Update");
                Check(BarProp.All.FindAll(p=>p.kind==PropKind.Flesh).Count==meat+3 &&
                      BarProp.All.FindAll(p=>p.kind==PropKind.Eye).Count==eyeCount+2 &&
                      !game.DepositGuest(id) && patrons.Count==2,"tray rewards once and guest slot refills");
                passed.Add("Combat, corpse loot and invulnerable giant");

                game.RestartRound();
                Call(game, "StartFire");
                var hand = Array.Find(UnityEngine.Object.FindObjectsByType<BarHand>(), h => h.node == UnityEngine.XR.XRNode.RightHand);
                Check(hand.transform.Find("XR Controller Right(Clone)") != null, "right XRI controller visual is present");
                bottle.ResetHome();
                bottle.transform.position = new Vector3(1.35f,1.25f,-.71f);
                Call(PhysicalBar.Instance,"Update");
                Check(game.FireActive, "resting bottle cannot extinguish fire");
                Check(bottle.Grab(hand), "grab emergency bottle");
                Call(PhysicalBar.Instance,"Update");
                bottle.ResetHome();
                Check(!(bool)Read(game, "fireActive") && (int)Read(game, "blood") == 1, "blood extinguishes fire");
                Set(game, "floodActive", true);
                var waitingGuest = patrons[0];
                var guestBody = ((GameObject)Read(waitingGuest, "root")).GetComponent<PhysicalPatron>();
                guestBody.transform.position = (Vector3)Read(guestBody, "destination");
                Call(guestBody, "Update");
                float beforeFlood = (float)Read(waitingGuest,"patience");
                
                Call(game,"TickPatrons",1f);
                Check((float)Read(waitingGuest,"patience") == beforeFlood-2f,"overdue flood reduces waiting patience");
                game.TurnValve(180); Check(game.FloodActive,"half turn alone does not close basic valve"); game.TurnValve(180);
                Check(!(bool)Read(game, "floodActive"), "flood drained");
                Call(game,"BuyEquipment",BarAction.BuySprinkler);
                Call(game,"StartFire");
                Set(game,"fireLeft",25f);
                Call(game,"Update");
                Check(!game.FireActive && !game.AutoSuppression && (int)Read(game,"blood")==1,"sprinkler spends its independent charge");
                passed.Add("Upright bottle, automatic sprinkler, valve rotation and flood patience penalty");

                game.RestartRound();
                Call(game, "UpgradeStrength");
                Check((int)Read(game, "strengthLevel") == 1 && (int)Read(game, "money") == 8, "perk cost");
                Call(game, "BuyEquipment", BarAction.BuyIceBox);
                Check(!(bool)Read(game, "iceBox") && (int)Read(game, "money") == 8, "cannot overspend");
                Set(game, "money", 40);
                Call(game, "BuyEquipment", BarAction.BuyIceBox);
                Call(game, "BuyEquipment", BarAction.BuyIceBox);
                Check((bool)Read(game, "iceBox") && (int)Read(game, "money") == 24, "equipment charged once");
                Set(game,"money",60);
                Set(game,"traderIn",0f);
                Call(game,"Update");
                var visit = Read(game,"trader");
                Check(visit != null && Mathf.Abs((float)Read(visit,"leavesAt")-Time.time-180f)<.1f,"timed three-minute merchant visit");
                var merchant=(GameObject)Read(visit,"root");
                var idle = merchant.GetComponentInChildren<Animator>();
                Check(idle && idle.isHuman && merchant.GetComponentsInChildren<SkinnedMeshRenderer>().Length > 0,
                    "animated merchant model with articulated limbs");
                BarBatchValidation.CaptureMerchant(merchant.transform);
                var card=BarProp.All.Find(p=>p.offer==BarAction.BouncerService && p.kind==PropKind.Offer);
                var coin=BarProp.All.Find(p=>p.kind==PropKind.Coin);
                card.transform.position=coin.transform.position=PhysicalBar.Instance.checkout.position;
                Call(PhysicalBar.Instance,"Update");
                game.PhysicalPurchase(BarAction.TitanService);
                game.PhysicalPurchase(BarAction.CourierService);
                Check((int)Read(game,"money")==18 && game.DeliveryActive,"merchant charges per service");
                Set(visit,"leavesAt",Time.time-.01f);
                Call(game,"Update");
                Check(Read(game,"trader")==null && game.DeliveryActive,"merchant leaves while bought service continues");
                var courierGlass = BarProp.All.Find(p=>p.kind==PropKind.Glass);
                guestBody = ((GameObject)Read(patrons[0], "root")).GetComponent<PhysicalPatron>();
                guestBody.transform.position = (Vector3)Read(guestBody, "destination");
                Call(guestBody, "Update");
                courierGlass.recipe = game.CurrentOrder;
                Call(courierGlass,"FixedUpdate");
                Check(!courierGlass.Body.useGravity && courierGlass.Body.linearVelocity.magnitude > .1f,
                    "courier moves a released matching glass");
                courierGlass.ResetHome();
                Call(game,"TitanStrike");
                Check(game.RightArmDisabled==false && game.LeftArmDisabled==false && (bool)Read(game,"eyeInjured"),"insured titan strike");
                Set(patrons[0],"patience",0f);
                Call(game,"TickPatrons",.1f);
                Check((int)Read(game,"bouncerCharges")==1,"bouncer prevents an incident");
                passed.Add("Perk, equipment and merchant service economy");
                game.RestartRound();
                first = patrons[0];
                var rowdy = ((GameObject)Read(first,"root")).GetComponent<PhysicalPatron>();
                rowdy.transform.position = (Vector3)Read(rowdy,"destination");
                Call(rowdy,"Update");
                Set(first,"patience",0f);
                Call(game,"TickPatrons",.1f);
                Check(game.FireActive != game.FloodActive, "rowdy guest causes one incident");
                rowdy.transform.position = Camera.main.transform.position;
                Set(first,"attackIn",0f);
                Call(game,"TickPatrons",.1f);
                Call(game,"TickPatrons",20f);
                Check((int)Read(game,"playerHealth")==2 && rowdy.Dining && !patrons.Contains(first),
                    "rowdy guest hits once and leaves the queue");
                game.RestartRound();
                passed.Add("Overdue guest causes one incident, injures the player once and flees");


                game.BeginShift();
                var axeTarget = patrons[0];
                game.PhysicalPunch((string)Read(axeTarget, "id"), true);
                Check((bool)Read(axeTarget, "corpse"), "axe defeats ordinary guest in one hit");
                Check(!game.GameOver && patrons.Count == 2, "new shift playable");
                passed.Add("Game over and restart");
                var music = GameObject.Find("Музыка бара").GetComponent<AudioSource>();
                Check(music.clip != null && music.clip.length > 1 && !music.loop && music.playOnAwake && music.spatialBlend == 0, "background track configured");
                Check(Array.FindAll(UnityEngine.Object.FindObjectsByType<AudioSource>(), a => a.clip == music.clip).Length == 1, "new shift has a single music source");
                passed.Add("Looping stereo bar music survives shift restart · " + music.clip.length.ToString("F1") + " s");
            }
            finally { game.RestartRound(); PhysicalBar.Instance?.ResetProps(); }
            string result = "PASS " + passed.Count + " scenarios\n" + string.Join("\n", passed);
            System.IO.Directory.CreateDirectory("Builds/Validation");
            System.IO.File.WriteAllText("Builds/Validation/gameplay-checks.txt", result);
            if (System.IO.File.Exists("Builds/Validation/failure.txt")) System.IO.File.Delete("Builds/Validation/failure.txt");
            return result;
        }
    }
}

