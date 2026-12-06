using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Zombar
{
    public sealed class PhysicalBar : MonoBehaviour
    {
        public static PhysicalBar Instance { get; private set; }
        public BarProp shaker;
        public GameObject leftController, rightController;
        public Transform checkout;
        public Transform helper;
        public Transform workSurface;

        private float wipeDistance;
        private float injection;
        private float bellCooldown;
        private float refillAt;
        private float nextDonorAttempt;
        private float fireSplashUntil;
        private BarProp fireBottle;
        private readonly List<BarProp> frameProps = new List<BarProp>();
        private readonly List<PhysicalPatron> patronBuffer = new List<PhysicalPatron>();
        private LineRenderer stream;
        private const float PourReach = .14f;
        private BarProp filledGlass;
        private float drinkStreamUntil;
        private BarProp selectedOffer;
        public BarProp CheckoutOffer => selectedOffer;
        public BarMixer Mixer { get; private set; }
        private ZombieBarGame Game => ZombieBarGame.Instance;
        public static readonly string[] Recipes = CocktailRecipes.Names;

        private void Awake() { Instance = this; }
        private Transform storage;
        private DonorParts donorParts;
        private void Start()
        {
            storage = GameObject.Find("Поднос ингредиентов")?.transform;
            if (storage)
            {
                var sign = new GameObject("Подпись хранилища").AddComponent<TextMesh>();
                sign.transform.SetParent(transform,false);
                sign.transform.position = storage.position + new Vector3(0,.14f,.22f);
                sign.text = "ЗАПАСЫ: глаз · плоть · гриб · рыбьи кости\nПоложите руку на поднос";
                sign.anchor = TextAnchor.MiddleCenter; sign.alignment = TextAlignment.Center;
                sign.characterSize = .003f; sign.fontSize = 36;
            }
            var arm = BarProp.All.Find(p => p.kind == PropKind.HelperArm);
            var eye = BarProp.All.Find(p => p.kind == PropKind.HelperEye);
            if (helper && arm && eye)
            {
                donorParts = gameObject.AddComponent<DonorParts>();
                donorParts.Bind(helper, arm, eye);
            }
            var camera = Camera.main;
            if (camera != null)
            {
                Transform space = camera.transform.parent;
                foreach (XRNode node in new[] { XRNode.LeftHand, XRNode.RightHand })
                {
                    var obj = new GameObject(node == XRNode.LeftHand ? "Левая физическая рука" : "Правая физическая рука");
                    obj.AddComponent<BarHand>().Initialize(node, space, camera, node == XRNode.LeftHand ? leftController : rightController);
                }
            }
            var lineObject = new GameObject("Струя крови");
            stream = lineObject.AddComponent<LineRenderer>();
            stream.positionCount = 2;
            stream.startWidth = 0.012f; stream.endWidth = 0.008f;
            stream.sharedMaterial = new Material(Resources.Load<Material>("PhysicalBar/BloodStream"));
            stream.sharedMaterial.color = new Color(0.42f, 0.015f, 0.025f);
            stream.enabled = false;
            foreach (var prop in BarProp.All)
            {
                if (prop.kind != PropKind.Glass) continue;
                var liquidRenderer = System.Array.Find(prop.GetComponentsInChildren<Renderer>(), renderer => renderer.name == "Liquid");
                if (liquidRenderer != null)
                {
                    prop.SetDrinkRenderer(liquidRenderer);
                    continue;
                }
                var liquid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                liquid.name = "Drink liquid";
                Destroy(liquid.GetComponent<Collider>());
                liquid.transform.SetParent(prop.transform, false);
                liquid.transform.localPosition = Vector3.up * .14f;
                liquid.transform.localScale = new Vector3(.064f, .003f, .064f);
                liquidRenderer = liquid.GetComponent<Renderer>();
                liquidRenderer.sharedMaterial = Resources.Load<Material>("PhysicalBar/BloodStream");
                prop.SetDrinkRenderer(liquidRenderer);
            }
            var pump = BarProp.All.Find(p => p.kind == PropKind.Pump);
            if (pump) pump.gameObject.AddComponent<FloodValve>().Install(pump);
            RefillTray();
            gameObject.AddComponent<BarWorkflow>();
            Mixer = gameObject.AddComponent<BarMixer>();

        }

        public static GameObject MakeVisual(string model, Transform parent, Vector3 size, Color tint)
        {
            var prefab = Resources.Load<GameObject>("PhysicalBar/Props/" + model);
            if (prefab == null) prefab = Resources.Load<GameObject>("PhysicalBar/Models/" + model);
            if (prefab == null) throw new System.InvalidOperationException("Missing authored model: " + model);
            var obj = Instantiate(prefab, parent, false);
            obj.name = model;
            return obj;
        }

        public static BarProp MakeProp(PropKind kind, Vector3 position, bool anchored = false)
        {
            var obj = new GameObject(kind.ToString());
            obj.transform.position = position;
            var visual = MakeVisual(kind == PropKind.HelperArm ? "Arm" : kind == PropKind.HelperEye ? "Eye" : kind.ToString(), obj.transform, Vector3.one, Color.white);
            if (kind == PropKind.Mushroom || kind == PropKind.FishBones)
            {
                var meshBounds = visual.GetComponentInChildren<Renderer>().bounds;
                visual.transform.localScale *= (kind == PropKind.Mushroom ? .06f : .11f) / Mathf.Max(meshBounds.size.x,meshBounds.size.y,meshBounds.size.z);
            }
            var bounds = new Bounds(position, Vector3.zero);
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(renderer.bounds);
            var collider = obj.AddComponent<BoxCollider>();
            collider.center = obj.transform.InverseTransformPoint(bounds.center);
            collider.size = kind == PropKind.Eye || kind == PropKind.Flesh ? bounds.size : Vector3.Max(bounds.size, Vector3.one * 0.035f);
            var rb = obj.AddComponent<Rigidbody>();
            rb.mass = kind == PropKind.Cleaver ? 0.65f : 0.18f;
            rb.isKinematic = anchored;
            var prop = obj.AddComponent<BarProp>();
            prop.kind = kind; prop.anchored = anchored;
            prop.home = position; prop.homeRotation = Quaternion.identity;
            return prop;
        }

        public BarProp SpawnIngredient(PropKind kind, Vector3 position)
        {
            var prop = MakeProp(kind, position);
            prop.label = kind == PropKind.Eye ? "Глаз — бросьте в шейкер" : "Плоть — бросьте в шейкер";
            return prop;
        }

        private void RefillTray()
        {
            if (Game == null || Game.MenuOpen) return;
            if (!BarProp.All.Exists(p => p.kind == PropKind.Mushroom)) MakeProp(PropKind.Mushroom,new Vector3(-.4f,1.28f,-.50f));
            if (!BarProp.All.Exists(p => p.kind == PropKind.FishBones)) MakeProp(PropKind.FishBones,new Vector3(-.4f,1.28f,-.66f));
            int eyes = 0, flesh = 0;
            foreach (var item in BarProp.All) { if (item.kind == PropKind.Eye) eyes++; if (item.kind == PropKind.Flesh) flesh++; }
            if (eyes < 2 && Game.TakePhysicalStock(PropKind.Eye)) SpawnIngredient(PropKind.Eye, new Vector3(-0.65f + eyes * 0.13f, 1.28f, -0.42f));
            if (flesh < 2 && Game.TakePhysicalStock(PropKind.Flesh)) SpawnIngredient(PropKind.Flesh, new Vector3(-0.65f + flesh * 0.14f, 1.28f, -0.68f));
        }

        public bool AddIngredient(BarProp container, PropKind ingredient)
        {
            if (Mixer != null && Mixer.Running) return false;
            if (container == null || container.kind != PropKind.Shaker || container.recipe >= 0 || container.PortionCount >= 3) return false;
            if (ingredient == PropKind.Eye) container.eyes++;
            else if (ingredient == PropKind.Flesh) container.flesh++;
            else if ((ingredient == PropKind.Mushroom || ingredient == PropKind.FishBones) && !container.extra.HasValue) container.extra = ingredient;
            else if (ingredient == PropKind.BloodBottle) container.blood++;
            else return false;
            container.mixed = 0;
            Game?.Tell("В шейкере: кровь " + container.blood + ", глаза " + container.eyes + ", плоть " + container.flesh + ". Нажмите кнопку миксера.");
            return true;
        }

        public bool FinishMix(BarProp container)
        {
            int recipe = CocktailRecipes.Match(container.blood, container.eyes, container.flesh, container.extra);
            if (recipe < 0) { Game?.Tell("Смесь испорчена. Переверните шейкер над раковиной справа."); return false; }
            container.recipe = recipe;
            container.quality = Game != null ? Game.PhysicalQuality : 50;
            Game?.Tell(Recipes[recipe] + " готов. Поднесите пустой бокал к чаше.");
            return true;
        }

        public bool TransferDrink(BarProp source, BarProp glass)
        {
            if (source.recipe < 0 || glass.kind != PropKind.Glass || glass.recipe >= 0) return false;
            glass.recipe = source.recipe; glass.quality = source.quality;
            source.extra = null; source.recipe = -1; source.blood = source.eyes = source.flesh = 0; source.mixed = 0;
            glass.SetDrinkVisible(true);
            Game?.Tell("Поднесите стакан клиенту. Его заказ на карточке.");
            return true;
        }

        private void Update()
        {
            if (Game == null || Game.MenuOpen) return;
            stream.enabled = false;
            if (Time.time >= refillAt && !Game.GameOver) { refillAt = Time.time + 3; RefillTray(); }
            frameProps.Clear(); frameProps.AddRange(BarProp.All);
            selectedOffer = null;
            if (checkout != null)
                foreach (var candidate in frameProps)
                    if (candidate != null && candidate.kind == PropKind.Offer && !candidate.IsHeld &&
                        Vector3.Distance(candidate.transform.position, checkout.position) < 0.23f)
                    { selectedOffer = candidate; break; }
            foreach (var prop in frameProps)
            {
                if (prop == null || Time.time < prop.readyAt) continue;
                float distance = prop.kind == PropKind.Bell || prop.kind == PropKind.Rag || prop.kind == PropKind.Cleaver
                    ? prop.SampleMovement() : 0f;
                if (prop.kind == PropKind.Bell && prop.IsHeld && distance > 0.015f && Time.time >= bellCooldown)
                {
                    bellCooldown = Time.time + 2;
                    if (Game.GameOver) { Game.RestartRound(); ResetProps(); }
                    continue;
                }
                if (Game.GameOver) continue;
                if (prop.kind == PropKind.DownedGuest && !prop.IsHeld && storage)
                {
                    Vector3 target = storage.position + Vector3.up*.15f;
                    Vector3 closest = prop.GetComponent<BoxCollider>().ClosestPoint(target);
                    if (Vector3.Distance(target,closest) < .20f && Game.DepositGuest(prop.GetComponent<PhysicalPatron>().id))
                    {
                        for (int i=0;i<5;i++)
                            SpawnIngredient(i<3 ? PropKind.Flesh : PropKind.Eye,
                                storage.position + new Vector3((i%3-1)*.12f,.09f,(i/3-.5f)*.16f));
                        continue;
                    }
                }
                if (prop.kind == PropKind.DonorArm && !prop.IsHeld && storage &&
                    Mathf.Abs(prop.transform.position.x-storage.position.x)<.31f &&
                    Mathf.Abs(prop.transform.position.z-storage.position.z)<.30f &&
                    Mathf.Abs(prop.transform.position.y-storage.position.y)<.22f)
                {
                    prop.gameObject.SetActive(false);
                    Destroy(prop.gameObject);
                    int portions = Random.Range(1,3);
                    for (int i=0;i<portions;i++) SpawnIngredient(PropKind.Flesh,storage.position+new Vector3(i*.09f,.07f,.06f));
                    Game.Tell($"В лотке: плоть ×{portions}");
                    continue;
                }
                if (TryDepositIngredient(prop)) continue;
                if (prop.kind == PropKind.BloodBottle || prop.kind == PropKind.Shaker) ProcessPour(prop);
                if (prop.kind == PropKind.Glass && prop.recipe >= 0) TryServeGlass(prop);
                if (prop.kind == PropKind.Rag && prop.IsHeld && Mathf.Abs(prop.transform.position.y - 1.23f) < 0.15f)
                { wipeDistance += distance; if (wipeDistance > 0.8f) { Game.PhysicalWipe(); wipeDistance = 0; } }
                if (prop.kind == PropKind.Cleaver && prop.IsHeld && distance > 0.01f)
                    CutNearbyPatrons(prop.transform.position, distance);
                if ((prop.kind == PropKind.HelperArm || prop.kind == PropKind.HelperEye) && prop.IsHeld && Vector3.Distance(prop.transform.position, prop.home) > 0.2f)
                    TearHelper(prop);
                if (prop.kind == PropKind.Syringe && prop.IsHeld && Camera.main != null)
                {
                    bool touching = Vector3.Distance(prop.transform.position, Camera.main.transform.position - Vector3.up * 0.32f) < 0.23f;
                    injection = touching ? injection + Time.deltaTime : 0;
                    if (injection > 0.7f) { injection = 0; Game.PhysicalHeal(); prop.readyAt = Time.time + 2; }
                }
                if (prop.kind == PropKind.Coin && selectedOffer != null && !prop.IsHeld &&
                    Vector3.Distance(prop.transform.position, checkout.position) < 0.23f)
                {
                    Game.PhysicalPurchase(selectedOffer.offer);
                    selectedOffer.ResetHome();
                    selectedOffer = null;
                    prop.ResetHome();
                }
            }
            if (fireBottle && Time.time < fireSplashUntil)
            {
                stream.enabled = true;
                stream.SetPosition(0,fireBottle.transform.TransformPoint(Vector3.up*.22f));
                stream.SetPosition(1,ZombieBarGame.FirePosition+Vector3.up*.25f);
            }
            else if (filledGlass != null && Time.time < drinkStreamUntil)
            {
                stream.enabled = true;
                stream.SetPosition(0, shaker.transform.TransformPoint(Vector3.up * .25f));
                stream.SetPosition(1, filledGlass.transform.TransformPoint(Vector3.up * .14f));
            }
        }

        private bool TryDepositIngredient(BarProp prop)
        {
            if (prop.kind != PropKind.Eye && prop.kind != PropKind.Flesh && prop.kind != PropKind.Mushroom && prop.kind != PropKind.FishBones)
                return false;
            if (shaker == null || shaker.IsHeld || Mixer.Running ||
                Vector3.Distance(prop.transform.position, shaker.transform.position + shaker.transform.up * 0.25f) >= 0.16f ||
                !AddIngredient(shaker, prop.kind)) return false;

            prop.gameObject.SetActive(false);
            Destroy(prop.gameObject);
            return true;
        }

        private void TryServeGlass(BarProp glass)
        {
            patronBuffer.Clear();
            patronBuffer.AddRange(PhysicalPatron.All);
            foreach (var patron in patronBuffer)
            {
                if (patron == null || !patron.AcceptsOrders ||
                    ((glass.IsHeld || Game.DeliveryActive) && patron.order != glass.recipe) ||
                    Vector3.Distance(glass.transform.position, patron.ReceivePosition) > 0.23f) continue;
                Game.PhysicalServe(patron.id, glass.recipe, glass.quality);
                glass.ResetHome();
                break;
            }
            patronBuffer.Clear();
        }

        private void CutNearbyPatrons(Vector3 position, float distance)
        {
            patronBuffer.Clear();
            patronBuffer.AddRange(PhysicalPatron.All);
            foreach (var patron in patronBuffer)
                if (patron != null && patron.Defeated && Vector3.Distance(position, patron.ReceivePosition) < 0.45f)
                    patron.Cut(distance);
            patronBuffer.Clear();
        }

        private bool bloodDoseLatched;
        private float bloodStreamUntil;

        private bool DoseBloodAtCup(BarProp bottle)
        {
            if (shaker == null || !bottle.IsHeld)
            {
                bloodDoseLatched = false;
                return false;
            }
            Vector3 rim = shaker.transform.TransformPoint(Vector3.up * .25f);
            var shape = bottle.GetComponent<Collider>();
            float gap = Vector3.Distance(rim, shape.ClosestPoint(rim));
            if (gap > .22f)
            {
                bloodDoseLatched = false;
                return false;
            }
            if (!bloodDoseLatched && gap <= PourReach)
            {
                bloodDoseLatched = true;
                if (shaker.recipe >= 0 || Mixer.Running || shaker.PortionCount >= 3)
                    return true;
                if (!Game.TakePhysicalStock(PropKind.BloodBottle))
                {
                    Game.Tell("Кровь закончилась. Пополните флягу у донора.");
                    return true;
                }
                AddIngredient(shaker, PropKind.BloodBottle);
                bottle.Holder.Pulse(.28f);
                bloodStreamUntil = Time.time + .3f;
                Game.Tell($"Кровь +1 · в чаше {shaker.blood}. Для второй порции отведите флягу и поднесите снова.");
            }
            if (Time.time < bloodStreamUntil)
            {
                stream.enabled = true;
                stream.SetPosition(0, bottle.transform.TransformPoint(Vector3.up * .28f));
                stream.SetPosition(1, rim);
            }
            return bloodDoseLatched;
        }

        private void ProcessPour(BarProp prop)
        {
            if (prop.kind == PropKind.BloodBottle)
            {
                if (prop.IsHeld && Game.PhysicalExtinguish(prop.transform.TransformPoint(Vector3.up * .22f)))
                {
                    prop.Holder.Pulse(.5f);
                    fireBottle = prop;
                    fireSplashUntil = Time.time + .32f;
                    prop.poured = true;
                    return;
                }
                if (Game.FireActive && !Game.HasBlood && prop.IsHeld && helper &&
                    Vector3.Distance(prop.transform.position, helper.position + Vector3.up * 1.1f) < .48f)
                {
                    if (Time.time >= nextDonorAttempt) { nextDonorAttempt = Time.time + 1f; Game.PhysicalDrawBlood(); }
                    prop.poured = Game.HasBlood;
                    return;
                }
                if (DoseBloodAtCup(prop)) return;
            }
            if (prop.kind == PropKind.Shaker && prop.recipe >= 0)
            {
                var shape = prop.GetComponent<Collider>();
                foreach (var glass in frameProps)
                {
                    if (glass == null || glass.kind != PropKind.Glass || glass.recipe >= 0 || !(glass.IsHeld || prop.IsHeld)) continue;
                    var rim = glass.transform.TransformPoint(Vector3.up * .14f);
                    if (Vector3.Distance(rim, shape.ClosestPoint(rim)) > PourReach) continue;
                    if (TransferDrink(prop, glass))
                    {
                        filledGlass = glass;
                        drinkStreamUntil = Time.time + .3f;
                        (glass.Holder ?? prop.Holder).Pulse(.28f);
                        return;
                    }
                }
            }
            bool tilted = Vector3.Dot(prop.transform.up, Vector3.up) < 0.2f;
            if (!tilted) { prop.poured = false; return; }
            if (!prop.IsHeld || prop.poured) return;
            Vector3 mouth = prop.transform.position + prop.transform.up * (prop.kind == PropKind.BloodBottle ? 0.28f : 0.25f);
            stream.enabled = true; stream.SetPosition(0, mouth); stream.SetPosition(1, mouth + Vector3.down * 0.28f);
            foreach (var candidate in frameProps)
            {
                if (candidate == null || candidate == prop) continue;
                Vector3 delta = mouth - (candidate.transform.position + Vector3.up * 0.08f);
                if (new Vector2(delta.x, delta.z).magnitude > 0.13f || delta.y < 0 || delta.y > 0.4f) continue;
                if (prop.kind == PropKind.Shaker && TransferDrink(prop, candidate)) { prop.poured = true; return; }
            }
            // A sink discards a bad mixture without creating free ingredients.
            if (prop.kind == PropKind.Shaker && Vector3.Distance(mouth, new Vector3(1.35f, 1.15f, -0.45f)) < 0.35f)
            { prop.extra = null; prop.blood = prop.eyes = prop.flesh = 0; prop.recipe = -1; prop.mixed = 0; prop.poured = true; Game.Tell("Шейкер промыт."); }
            if (prop.kind == PropKind.BloodBottle && helper != null && Vector3.Distance(mouth, helper.position + Vector3.up * 1.1f) < 0.35f)
            { Game.PhysicalDrawBlood(); prop.poured = true; }
        }

        private void TearHelper(BarProp prop)
        {
            bool eye = prop.kind == PropKind.HelperEye;
            var hand = prop.Holder;
            var item = SpawnIngredient(eye ? PropKind.Eye : PropKind.Flesh, prop.transform.position);
            if (!eye && donorParts) { item.kind = PropKind.DonorArm; item.label = "Рука · положите на поднос ингредиентов"; donorParts.DetachArm(item); }
            prop.Release(Vector3.zero); prop.transform.position = prop.home;
            hand.TakeDonorPart(item);
            prop.readyAt = Time.time + (eye ? 12 : 16);
            if (prop.attachedLimb != null) prop.attachedLimb.localScale = Vector3.zero;
            StartCoroutine(Regrow(prop));
            BarAudio.Play("harvest"); Game.Tell(eye ? "Глаз вырван. Новый вырастет через 12 секунд." : "Конечность отделена. Регенерация — 16 секунд.");
        }
        private System.Collections.IEnumerator Regrow(BarProp prop)
        {
            var renderers = prop.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers) r.enabled = false;
            while (prop != null && Time.time < prop.readyAt) yield return null;
            if (prop != null)
            {
                foreach (var r in renderers) r.enabled = true;
                if (prop.kind == PropKind.HelperArm && donorParts) donorParts.RestoreArm();
                if (prop.attachedLimb != null) prop.attachedLimb.localScale = Vector3.one;
            }
        }
        public void ResetProps()
        {
            bloodDoseLatched = false;
            bloodStreamUntil = 0;
            filledGlass = null;
            StopAllCoroutines();
            foreach (var prop in BarProp.All.ToArray())
            {
                if (prop.kind == PropKind.DownedGuest) continue;
                if (prop.kind == PropKind.DonorArm || prop.kind == PropKind.Eye || prop.kind == PropKind.Flesh || prop.kind == PropKind.Mushroom || prop.kind == PropKind.FishBones) { Destroy(prop.gameObject); continue; }
                if (prop.kind == PropKind.HelperArm && donorParts) donorParts.RestoreArm();
                if (prop.attachedLimb != null) prop.attachedLimb.localScale = Vector3.one;
                foreach (var renderer in prop.GetComponentsInChildren<Renderer>()) renderer.enabled = true;
                prop.ResetHome();
            }
            selectedOffer = null; injection = wipeDistance = 0;
            refillAt = Time.time + 0.5f;
        }
        private void OnDestroy() { if (stream != null) { Destroy(stream.sharedMaterial); Destroy(stream.gameObject); } }
    }
}




