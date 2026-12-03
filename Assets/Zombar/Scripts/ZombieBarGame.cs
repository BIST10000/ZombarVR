using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Zombar
{
    public sealed class ZombieBarGame : MonoBehaviour
    {
        private sealed class Patron
        {
            public string id;
            public string recipe;
            public GameObject root;
            public TextMesh sign;
            public BarTarget serveTarget;
            public BarTarget fightTarget;
            public BarTarget harvestTarget;
            public float patience, waited;
            public float attackIn;
            public int health;
            public bool angry;
            public bool giant;
            public bool corpse;
            public int displayedPatience = int.MinValue;
        }

        private sealed class Trader
        {
            public GameObject root;
            public float leavesAt;
        }

        public static ZombieBarGame Instance { get; private set; }
        public bool RightArmDisabled { get { return rightArmDisabled; } }
        public bool LeftArmDisabled { get { return leftArmDisabled; } }
        public bool MenuOpen { get; private set; } = true;
        public bool GameOver => gameOver;
        public BarHud Hud { get; private set; }
        public int PhysicalQuality => Mathf.Clamp(55 + qualityLevel * 12, 0, 100);
        public void Tell(string message) => Notify(message);
        public bool TakePhysicalStock(PropKind ingredient)
        {
            if (gameOver) return false;
            if (ingredient == PropKind.Eye && eyes > 0) { eyes--; return true; }
            if (ingredient == PropKind.Flesh && flesh > 0) { flesh--; return true; }
            if (ingredient == PropKind.BloodBottle && blood > 0) { blood--; return true; }
            return false;
        }
        public void PhysicalServe(string id, int recipe, int quality)
        {
            if (gameOver || recipe < 0 || recipe >= recipes.Length) return;
            readyDrink = recipes[recipe]; drinkQuality = quality;
            ServePatron(id); RefreshHud();
        }
        public int CurrentOrder
        {
            get
            {
                foreach (var patron in patrons)
                    if (!patron.corpse && !patron.root.GetComponent<PhysicalPatron>().Approaching) return System.Array.IndexOf(recipes, patron.recipe);
                return -1;
            }
        }

        public void PhysicalPunch(string id, bool axe = false) { if (!gameOver && !MenuOpen) PunchPatron(id, axe ? 2 : 1); }
        public void PhysicalHarvest(string id) { if (!gameOver) HarvestCorpse(id); }
        public bool FloodActive => floodActive;
        public float ValveAngle { get; private set; }
        private float ValveTarget => drainUpgrade ? 180f : 360f;
        private int displayedFloodProgress = -1;
        private string floodInstruction;
        public string FloodInstruction
        {
            get
            {
                int progress = Mathf.RoundToInt(100 * ValveAngle / ValveTarget);
                if (progress != displayedFloodProgress)
                {
                    displayedFloodProgress = progress;
                    floodInstruction = $"Вентиль у задней стены • {progress}% • терпение ×2";
                }
                return floodInstruction;
            }
        }
        public int FireSeconds => Mathf.CeilToInt(fireLeft);
        public bool SprinklerInstalled => sprinkler;
        public bool AutoSuppression => sprinklerCharged;
        public bool Installed(BarAction item) => item == BarAction.BuySprinkler && sprinkler ||
            item == BarAction.BuyDrain && drainUpgrade || item == BarAction.BuyIceBox && iceBox;
        private (int level, string text) strengthOffer, qualityOffer;
        public string OfferDescription(BarAction offer)
        {
            switch(offer)
            {
                case BarAction.BouncerService: return "Вышибала · 12 жет. • выведет двух дебоширов";
                case BarAction.TitanService: return "Полис · 14 жет. • руки защищены от двух ударов титана";
                case BarAction.CourierService: return "Курьер · 16 жет. • доставка бокалов на 2 минуты";
                case BarAction.BuySprinkler: return "Спринклер · 16 жет. • сам погасит один пожар. Затем +10 с на тушение.";
                case BarAction.BuyDrain: return "Редуктор · 16 жет. • пол-оборота вентиля вместо полного";
                case BarAction.UpgradeStrength:
                    if (strengthOffer.text == null || strengthOffer.level != strengthLevel)
                        strengthOffer = (strengthLevel, $"Сила · {12 + 10 * strengthLevel} жет. • +1 урона за удар");
                    return strengthOffer.text;
                case BarAction.UpgradeQuality:
                    if (qualityOffer.text == null || qualityOffer.level != qualityLevel)
                        qualityOffer = (qualityLevel, $"Рецепты · {12 + 10 * qualityLevel} жет. • выше качество и оплата");
                    return qualityOffer.text;
                default: return "Холодильник · 16 жет. • двойной выход плоти";
            }
        }
        public void PhysicalHeal() { if (!gameOver) RestoreBody(); }
        public void PhysicalDrawBlood() { if (!gameOver) DrawHelperBlood(); }
        public void PhysicalWipe() { if (!gameOver) { barDamage = Mathf.Max(0, barDamage - 1); Notify("Стойка вытерта."); } }
        public bool FireActive => fireActive;
        public string FireInstruction => blood > 0 ? "Поднесите флягу к кольцу в огне — кровь польётся сама." : "Фляга пуста. Поднесите её к крану донора.";
        public bool PhysicalExtinguish(Vector3 pourPosition)
        {
            if (gameOver || !fireActive || blood < 1) return false;
            var fire = fireVisual;
            if (fire == null || Vector3.Distance(pourPosition, fire.transform.position + Vector3.up * 0.25f) > 0.72f) return false;
            ExtinguishFire(); return true;
        }
        public void PhysicalPurchase(BarAction action)
        {
            if (gameOver) return;
            if (action == BarAction.BouncerService || action == BarAction.TitanService || action == BarAction.CourierService) BuyService(action);
            else if (action == BarAction.UpgradeQuality) UpgradeQuality();
            else if (action == BarAction.UpgradeStrength) UpgradeStrength();
            else if (action == BarAction.BuyIceBox || action == BarAction.BuySprinkler || action == BarAction.BuyDrain) BuyEquipment(action);
        }

        [Header("Starting stock")]
        [SerializeField] private int blood = 2;
        [SerializeField] private int eyes = 2;
        [SerializeField] private int flesh = 2;
        [SerializeField] private int bones;
        [SerializeField] private int money = 20;

        private readonly List<Patron> patrons = new List<Patron>();
        private readonly string[] recipes = CocktailRecipes.Names;
        private readonly Color zombieGreen = new Color(0.28f, 0.53f, 0.38f);
        private readonly Color zombiePurple = new Color(0.39f, 0.27f, 0.48f);

        private Camera playerCamera;
        private Trader trader;
        private string readyDrink = "";
        private int drinkQuality;
        private int qualityLevel;
        private int strengthLevel;
        private bool iceBox;
        private bool sprinkler;
        private bool sprinklerCharged;
        public bool HasBlood => blood > 0;
        public static readonly Vector3 FirePosition = new Vector3(1.35f,1.22f,-.27f);
        private bool drainUpgrade;
        private bool fireActive;
        private bool floodActive;
        private GameObject fireVisual, floodVisual;
        private bool gameOver;
        private bool rightArmDisabled;
        private bool leftArmDisabled;
        private bool eyeInjured;
        private float eventIn = 120f;
        private float traderIn = 32f;
        private float guestIn;
        private float hudIn;
        private float helperArmReady;
        private float helperEyeReady;
        private float helperBloodReady;
        private int bouncerCharges, titanCharges;
        private float deliveryUntil;
        public bool DeliveryActive => Time.time < deliveryUntil && !gameOver;
        private int servedCount;
        private int playerHealth = 3;
        private int barDamage;
        private float fireLeft;
        private Transform helperArm;
        private Transform helperEye;
        private float punchReady;

        private void Awake()
        {
            if (Instance != null && Instance != this)
                Destroy(Instance.gameObject);
            Instance = this;
            blood = Mathf.Max(1, blood);
            eyes = Mathf.Max(1, eyes);
            flesh = Mathf.Max(1, flesh);
        }

        private void OnEnable()
        {
            Instance = this;
            Hud = GetComponent<BarHud>();
        }

        private void Start()
        {
            playerCamera = Camera.main;
            if (playerCamera == null)
            {
                GameObject cameraObject = new GameObject("Bar View Camera");
                cameraObject.tag = "MainCamera";
                cameraObject.transform.position = new Vector3(0f, 1.6f, -3.2f);
                cameraObject.transform.rotation = Quaternion.identity;
                playerCamera = cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
                cameraObject.AddComponent<BarPlayerInput>();
            }

            Hud = gameObject.AddComponent<BarHud>();
            Hud.Initialize(playerCamera);
            if (BarAudio.Instance == null) gameObject.AddComponent<BarAudio>();
            var helper = GameObject.Find("Помощник · регенерирует");
            if (helper != null)
            {
                helperArm = helper.transform.Find("Левая рука");
                foreach (Transform part in helper.transform)
                    if (part.name.Contains("глаз") || part.name.Contains("Глаз")) { helperEye = part; break; }
            }
            BeginShift();
        }

        public void SetMenu(bool main)
        {
            if (main) { UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu"); return; }
            MenuOpen = true;
            Time.timeScale = 0;
            Hud.ShowMenu(playerCamera, main);
        }

        public void BeginShift()
        {
            MenuOpen = false;
            Time.timeScale = 1;
            Hud.HideMenu();
            FindAnyObjectByType<BarPlayerInput>()?.PlaceAtBar();
            bool retry = patrons.Count > 0;
            RestartRound();
            if (retry) PhysicalBar.Instance?.ResetProps();
        }

        private void OnDisable()
        {
            if (MenuOpen) Time.timeScale = 1;
        }

        private void Update()
        {
            if (MenuOpen) return;
            if (helperArm != null) helperArm.gameObject.SetActive(Time.time >= helperArmReady);
            if (helperEye != null) helperEye.gameObject.SetActive(Time.time >= helperEyeReady);
            float dt = Time.deltaTime;
            if (!gameOver)
                TickPatrons(dt);
            if (!gameOver)
            {
                if (trader != null && Time.time >= trader.leavesAt) CloseTrader(false);
                else if (trader == null && (traderIn -= dt) <= 0) SpawnTrader();
            }
            if (fireActive && !gameOver)
            {
                fireLeft -= dt;
                if (sprinklerCharged && fireLeft <= 26f)
                    {
                        sprinklerCharged = false; fireActive = false; DestroyHazard("ПОЖАР"); eventIn = 52f;
                        Notify("Спринклер погасил огонь резервной кровью. Заряд израсходован.");
                    }
                else if (fireLeft <= 0f)
                    FireSpreads();
            }

            if (!fireActive && !floodActive && !gameOver)
            {
                eventIn -= dt;
                if (eventIn <= 0f)
                    StartRandomEvent();
            }

            if (!gameOver && patrons.Count < 2)
            {
                guestIn -= dt;
                if (guestIn <= 0f)
                {
                    bool giant = servedCount >= 3 && Random.value < 0.34f;
                    SpawnPatron(giant);
                    guestIn = Random.Range(9f, 14f);
                }
            }

            if (Hud != null && hudIn <= 0f)
            {
                RefreshHud();
                hudIn = 0.25f;
            }
            hudIn -= dt;

        }

        public void Interact(BarTarget target)
        {
            if (target == null || gameOver)
                return;

            switch (target.action)
            {
                case BarAction.BrewBloodFlip: Brew(0); break;
                case BarAction.BrewRotSour: Brew(1); break;
                case BarAction.BrewEyeHighball: Brew(2); break;
                case BarAction.HarvestArm: HarvestHelperArm(); break;
                case BarAction.HarvestEye: HarvestHelperEye(); break;
                case BarAction.DrawBlood: DrawHelperBlood(); break;
                case BarAction.RestoreBody: RestoreBody(); break;
                case BarAction.ServePatron: ServePatron(target.subjectId); break;
                case BarAction.PunchPatron: PunchPatron(target.subjectId); break;
                case BarAction.HarvestCorpse: HarvestCorpse(target.subjectId); break;
                case BarAction.ExtinguishFire: ExtinguishFire(); break;
                case BarAction.PumpFlood: break;
                case BarAction.UpgradeQuality: UpgradeQuality(); break;
                case BarAction.UpgradeStrength: UpgradeStrength(); break;
                case BarAction.BuyIceBox: BuyEquipment(BarAction.BuyIceBox); break;
                case BarAction.BuySprinkler: BuyEquipment(BarAction.BuySprinkler); break;
                case BarAction.BuyDrain: BuyEquipment(BarAction.BuyDrain); break;
                case BarAction.CleanBar: CleanBar(); break;
                case BarAction.DismissTrader: CloseTrader(true); break;
            }
            RefreshHud();
        }

        private void Brew(int recipe)
        {
            if (!string.IsNullOrEmpty(readyDrink)) { Notify("Сначала отдайте уже приготовленный коктейль."); return; }
            int needBlood = CocktailRecipes.Portions[recipe].x;
            int needEyes = CocktailRecipes.Portions[recipe].y;
            int needFlesh = CocktailRecipes.Portions[recipe].z;
            if (blood < needBlood || eyes < needEyes || flesh < needFlesh)
            {
                Notify("Не хватает ингредиентов. Помощник восстанавливается рядом.");
                return;
            }

            blood -= needBlood;
            eyes -= needEyes;
            flesh -= needFlesh;
            readyDrink = recipes[recipe];
            drinkQuality = Mathf.Clamp(50 + qualityLevel * 12 + Random.Range(-8, 13), 0, 100);
            BarAudio.Play("brew");
            Notify("Готово: " + readyDrink + " · качество " + drinkQuality + "%");
        }

        private void ServePatron(string id)
        {
            Patron patron = FindPatron(id);
            if (patron == null || patron.corpse)
            {
                Notify("Этот клиент уже ушёл.");
                return;
            }
            if (string.IsNullOrEmpty(readyDrink))
            {
                Notify("Сначала смешайте коктейль на стойке.");
                return;
            }

            if (readyDrink == patron.recipe)
            {
                int payment = 7 + Mathf.RoundToInt(drinkQuality * 0.08f) + (qualityLevel > 0 ? qualityLevel : 0);
                int tip = patron.angry ? 0 : Mathf.CeilToInt(6f * Mathf.Clamp01(1f - patron.waited / 60f));
                money += payment + tip;
                servedCount++;
                BarAudio.Play("coin");
                patron.root.GetComponent<PhysicalPatron>().TakeDrink();
                if (patron.sign) patron.sign.gameObject.SetActive(false);
                patrons.Remove(patron);
                guestIn = Random.Range(5f,9f);
                readyDrink = "";
                Notify($"Оплата +{payment} • чаевые +{tip}" + (tip == 6 && servedCount % 3 == 1 ? "\n«Быстрее, чем в моей прошлой жизни!»" : ""));
            }
            else
            {
                patron.patience = Mathf.Max(0f, patron.patience - 14f);
                readyDrink = "";
                Notify("Не тот рецепт! Клиент теряет терпение.");
            }
        }

        private void TickPatrons(float dt)
        {
            for (int i = patrons.Count - 1; i >= 0; i--)
            {
                Patron patron = patrons[i];
                if (patron.corpse || patron.root.GetComponent<PhysicalPatron>().Approaching)
                    continue;
                if (!patron.angry)
                {
                    patron.waited += dt;
                    patron.patience -= floodActive ? 2f*dt : dt;
                    if (patron.patience <= 0f)
                    {
                        if (!patron.giant && bouncerCharges > 0)
                        {
                            bouncerCharges--;
                            SendAway(patron);
                            Notify("Вышибала проводил гостя. Обе стороны сохранили зубы.");
                            continue;
                        }
                        if (!patron.giant && floodActive && fireActive) continue;
                        patron.angry = true;
                        patron.attackIn = patron.giant ? 3f : 6f;
                        SetPatronLook(patron, true);
                        if (!patron.giant)
                        {
                            money = Mathf.Max(0,money-3);
                            if (floodActive || (!fireActive && Random.value < .5f)) StartFire(); else StartFlood();
                            var frightened = patrons.Find(other => other != patron && !other.angry && !other.corpse && !other.giant);
                            if (frightened != null)
                            {
                                if (patrons.IndexOf(frightened) < i) i--;
                                SendAway(frightened);
                            }
                            Notify("Дебошир забрал 3 жетона и устроил аварию. Берегитесь!");
                        }
                        else Notify("ТИТАН ВЗБЕСИЛСЯ! Его нельзя победить.");
                    }
                }
                else
                {
                    patron.attackIn -= dt;
                    if (patron.attackIn <= 0f && patron.root.GetComponent<PhysicalPatron>().WithinReach)
                    {
                        if (patron.giant) TitanStrike(); else DamagePlayer("Дебошир ударил бармена");
                        if (!patron.giant)
                        {
                            SendAway(patron);
                            continue;
                        }
                        patron.attackIn = patron.giant ? 3.5f : 7.5f;
                    }
                }
                UpdatePatronSign(patron);
            }
        }

        private void PunchPatron(string id, int damage = 1)
        {
            if (Time.time < punchReady) return;
            punchReady = Time.time + 0.4f;
            Patron patron = FindPatron(id);
            if (patron == null || patron.corpse)
                return;
            if (patron.giant)
            {
                TitanStrike();
                SetPatronLook(patron, true);
                patron.angry = true;
                patron.attackIn = Mathf.Min(patron.attackIn, 2f);
                return;
            }

            if (!patron.angry)
            {
                patron.angry = true;
                patron.attackIn = 6f;
            }
            patron.health -= damage + strengthLevel;
            BarAudio.Play("hit");
            SetPatronLook(patron, true);
            if (patron.health <= 0)
            {
                patron.corpse = true;
                patron.angry = false;
                if (patron.serveTarget != null) patron.serveTarget.gameObject.SetActive(false);
                if (patron.fightTarget != null) patron.fightTarget.gameObject.SetActive(false);
                patron.root.GetComponent<PhysicalPatron>().Defeat();
                Notify("Дебошир повержен. Его тело можно переработать в ингредиенты.");
            }
            else
            {
                Notify("Удар! Ещё " + patron.health + " попадание(й) до победы.");
            }
        }

        private void HarvestCorpse(string id)
        {
            Patron patron = FindPatron(id);
            if (patron == null || !patron.corpse)
                return;
            flesh += iceBox ? 4 : 2;
            blood += 1;
            bones++;
            RemovePatron(patron);
            BarAudio.Play("harvest");
            Notify("Получены плоть и кровь. Холодильник увеличивает добычу плоти.");
        }

        private void SpawnPatron(bool giant)
        {
            string id = "guest_" + System.Guid.NewGuid().ToString("N").Substring(0, 7);
            int recipe = servedCount == 0 ? (giant ? 1 : 0) : Random.Range(0, recipes.Length);
            bool leftSlotUsed = false;
            bool rightSlotUsed = false;
            for (int i = 0; i < patrons.Count; i++)
            {
                if (patrons[i].corpse) continue;
                if (patrons[i].root.transform.position.x < 0f) leftSlotUsed = true;
                else rightSlotUsed = true;
            }
            if (leftSlotUsed && rightSlotUsed) return;
            float x = leftSlotUsed ? (giant ? 1.05f : 0.72f) : -0.72f;
            Vector3 position = new Vector3(x, 0f, 0.55f);
            GameObject body = CreatePatronModel(id, position, giant);
            var visitor = body.GetComponent<PhysicalPatron>();
            visitor.order = recipe;
            visitor.Enter(position, true);
            Patron patron = new Patron
            {
                id = id,
                recipe = recipes[recipe],
                root = body,
                patience = servedCount == 0 ? 300f : giant ? 180f : Random.Range(150f, 180f),
                health = 2,
                giant = giant,
                angry = false,
                attackIn = 6f
            };
            patrons.Add(patron);
            UpdatePatronSign(patron);
        }

        private bool nextPatronIsFemale;
        private GameObject CreatePatronModel(string id, Vector3 position, bool giant)
        {
            var prefab = Resources.Load<GameObject>("PhysicalBar/" + (giant ? "Titan" : nextPatronIsFemale ? "PatronFemale" : "PatronMale"));
            if (!giant) nextPatronIsFemale = !nextPatronIsFemale;
            if (prefab == null) throw new System.InvalidOperationException("Run PhysicalBarSceneBuilder.Build before playing.");
            var root = Instantiate(prefab, position, Quaternion.identity);
            root.name = giant ? "Титан-клиент" : "Зомби-клиент";

            var actor = root.AddComponent<PhysicalPatron>();
            actor.id = id; actor.giant = giant;
            var sign = CreateText("Заказ", root.transform, new Vector3(0, giant ? 2.15f : 1.78f, 0), 0.03f, 40, Color.white);
            var layout = sign.GetComponent<BarLabelLayout>();
            layout.width = 0.60f; layout.height = 0.12f;
            pendingSigns[id] = sign;
            return root;
        }

        private readonly Dictionary<string, TextMesh> pendingSigns = new Dictionary<string, TextMesh>();

        private void UpdatePatronSign(Patron patron)
        {
            if (patron.sign == null)
            {
                pendingSigns.TryGetValue(patron.id, out patron.sign);
                pendingSigns.Remove(patron.id);
            }
            if (patron.sign == null) return;
            int seconds = patron.angry ? -1 : Mathf.Max(0, Mathf.CeilToInt(patron.patience));
            if (patron.displayedPatience == seconds) return;
            patron.displayedPatience = seconds;
            string mood = patron.angry ? "БУЯНИТ" : $"ЖДЁТ {seconds}с";
            patron.sign.text = (patron.giant ? "ТИТАН · " : "") + patron.recipe + "\n" + mood;
            patron.sign.color = patron.angry ? new Color(1f, 0.35f, 0.24f) : Color.white;
        }

        private void SetPatronLook(Patron patron, bool angry)
        {
            var actor = patron.root.GetComponent<PhysicalPatron>();
            if (actor != null) actor.SetAngry(angry);
            Renderer[] renderers = patron.root.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                string partName = renderers[i].gameObject.name;
                if (renderers[i] is MeshRenderer &&
                    (partName.StartsWith("Лицо ·") || partName.StartsWith("Кожа ·")))
                {
                    Material material = renderers[i].material;
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", angry ? new Color(0.65f, 0.2f, 0.2f) : zombieGreen);
                    else if (material.HasProperty("_Color")) material.color = angry ? new Color(0.65f, 0.2f, 0.2f) : zombieGreen;
                }
            }
        }

        private void RemovePatron(Patron patron)
        {
            if (patron.root != null) Destroy(patron.root);
            if (patron.serveTarget != null) Destroy(patron.serveTarget.gameObject);
            if (patron.fightTarget != null) Destroy(patron.fightTarget.gameObject);
            if (patron.harvestTarget != null) Destroy(patron.harvestTarget.gameObject);
            pendingSigns.Remove(patron.id);
            patrons.Remove(patron);
            guestIn = Random.Range(5f, 9f);
        }

        private Patron FindPatron(string id)
        {
            for (int i = 0; i < patrons.Count; i++)
                if (patrons[i].id == id) return patrons[i];
            return null;
        }

        private void HarvestHelperArm()
        {
            if (Time.time < helperArmReady) { Notify("Помощник отращивает новую конечность."); return; }
            flesh += iceBox ? 3 : 2;
            bones += 1;
            helperArmReady = Time.time + 16f;
            BarAudio.Play("harvest");
            Notify("Помощник отдал конечность. Он восстановится через 16 секунд.");
        }

        private void HarvestHelperEye()
        {
            if (Time.time < helperEyeReady) { Notify("Глаз помощника ещё восстанавливается."); return; }
            eyes += 2;
            helperEyeReady = Time.time + 12f;
            BarAudio.Play("harvest");
            Notify("Получено два глаза. Помощник уже восстанавливается.");
        }

        private void DrawHelperBlood()
        {
            if (Time.time < helperBloodReady) { Notify("Помощник снова наберётся крови через пару секунд."); return; }
            blood += 2;
            helperBloodReady = Time.time + 8f;
            Notify("Получена свежая кровь для коктейлей и тушения.");
        }

        private void RestoreBody()
        {
            if (!rightArmDisabled && !leftArmDisabled && !eyeInjured) { Notify("Пока нечего восстанавливать."); return; }
            if (blood < 2) { Notify("Нужно 2 порции крови для восстановления."); return; }
            blood -= 2;
            rightArmDisabled = false;
            leftArmDisabled = false;
            eyeInjured = false;
            playerHealth = 3;
            RemoveVignette();
            Notify("Помощник восстановил зрение и обе руки.");
        }

        private void TitanStrike()
        {
            if (titanCharges > 0)
            {
                titanCharges--;
                eyeInjured = true;
                CreateVignette();
                Notify("Страховка приняла удар. Руки целы, обзор сужен.");
                return;
            }
            DamagePlayer("Титан ударил бармена");
            eyeInjured = true;
            CreateVignette();
        }

        private void SendAway(Patron guest)
        {
            patrons.Remove(guest);
            if (guest.sign) guest.sign.gameObject.SetActive(false);
            guest.root.GetComponent<PhysicalPatron>().LeaveBar();
            guestIn = Random.Range(5f,9f);
        }

        private void DamagePlayer(string reason)
        {
            if (gameOver) return;
            BarAudio.Play("hurt");
            playerHealth--;
            if (!rightArmDisabled && !leftArmDisabled)
            {
                if (Random.value < 0.55f) rightArmDisabled = true;
                else leftArmDisabled = true;
            }
            else if (!eyeInjured)
            {
                eyeInjured = true;
                CreateVignette();
            }
            else if (!rightArmDisabled) rightArmDisabled = true;
            else if (!leftArmDisabled) leftArmDisabled = true;

            Notify(reason + " · травма. Помощник может восстановить тело.");
            if (playerHealth <= 0)
            {
                gameOver = true;
                RefreshHud();
                SetMenu(false);
            }
        }

        private void CreateVignette()
        {
            if (playerCamera == null || playerCamera.transform.Find("Зрение сужено") != null) return;
            Transform mask = new GameObject("Зрение сужено").transform;
            mask.SetParent(playerCamera.transform, false);
            Color tint = new Color(0.015f, 0.006f, 0.025f, 0.92f);
            Material material = CreateMaterial(tint);
            CreateMaskPanel(mask, material, new Vector3(-0.142f, 0f, 0.26f), new Vector3(0.11f, 0.54f, 1f));
            CreateMaskPanel(mask, material, new Vector3(0.142f, 0f, 0.26f), new Vector3(0.11f, 0.54f, 1f));
            CreateMaskPanel(mask, material, new Vector3(0f, 0.19f, 0.26f), new Vector3(0.42f, 0.09f, 1f));
            CreateMaskPanel(mask, material, new Vector3(0f, -0.19f, 0.26f), new Vector3(0.42f, 0.09f, 1f));
        }

        private void CreateMaskPanel(Transform parent, Material material, Vector3 position, Vector3 scale)
        {
            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            panel.name = "Поле зрения";
            panel.transform.SetParent(parent, false);
            panel.transform.localPosition = position;
            panel.transform.localScale = scale;
            Collider collider = panel.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            panel.GetComponent<Renderer>().material = material;
            panel.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            panel.GetComponent<Renderer>().receiveShadows = false;
        }

        private void RemoveVignette()
        {
            if (playerCamera == null) return;
            Transform mask = playerCamera.transform.Find("Зрение сужено");
            if (mask != null) Destroy(mask.gameObject);
        }

        private void StartRandomEvent()
        {
            if (Random.value < 0.58f)
            {
                StartFire();
            }
            else
            {
                StartFlood();
            }
        }

        private void StartFlood()
        {
            floodActive = true;
            ValveAngle = 0;
            MakeHazardVisual("ПОТОП", new Vector3(-1.4f,.12f,-.4f), new Color(.1f,.5f,.92f));
            Notify("Потоп! Гости теряют терпение вдвое быстрее. Закройте подсвеченный вентиль.");
        }

        private void StartFire()
        {
            if (fireActive) return;
            fireActive = true;
            fireLeft = sprinkler ? 28f : 18f;
            MakeHazardVisual("ПОЖАР", FirePosition, new Color(1f, 0.23f, 0.04f));
            BarAudio.Play("alarm");
            Notify("Пожар! " + FireInstruction);
        }

        private void FireSpreads()
        {
            fireActive = false;
            DestroyHazard("ПОЖАР");
            barDamage++;
            money = Mathf.Max(0, money - (sprinkler ? 3 : 6));
            Notify("Огонь распространился по бару. Утеряны жетоны и часть запасов.");
            blood = Mathf.Max(0, blood - 1);
            eventIn = Random.Range(42f, 58f);
        }

        private void ExtinguishFire()
        {
            if (!fireActive) { Notify("Сейчас пожара нет."); return; }
            if (blood < 1) { Notify("Чтобы потушить огонь, нужна хотя бы одна порция крови."); return; }
            blood--;
            fireActive = false;
            DestroyHazard("ПОЖАР");
            eventIn = Random.Range(48f, 65f);
            Notify("Кровь погасила пожар. Бар спасён!");
        }

        public void TurnValve(float degrees)
        {
            if (!floodActive || gameOver) return;
            ValveAngle = Mathf.Clamp(ValveAngle+degrees,0,ValveTarget);
            if (ValveAngle < ValveTarget) return;
            floodActive = false;
            DestroyHazard("ПОТОП");
            money += 3;
            eventIn = Random.Range(48f,65f);
            Notify("Вентиль закрыт. Вода ушла. +3 жетона.");
        }

        private void UpgradeQuality()
        {
            int cost = 12 + qualityLevel * 10;
            if (money < cost) { Notify("Для рецептов нужно " + cost + " жетонов."); return; }
            money -= cost;
            qualityLevel++;
            Notify("Рецепты улучшены. Коктейли дают больше жетонов.");
        }

        private void UpgradeStrength()
        {
            int cost = 12 + strengthLevel * 10;
            if (money < cost) { Notify("Для силы нужно " + cost + " жетонов."); return; }
            money -= cost;
            strengthLevel++;
            Notify("Сила увеличена: один удар наносит " + (1 + strengthLevel) + " урона.");
        }

        private void BuyEquipment(BarAction item)
        {
            int cost = 16;
            if (money < cost) { Notify("Оборудование стоит 16 жетонов."); return; }
            switch (item)
            {
                case BarAction.BuyIceBox:
                    if (iceBox) { Notify("Холодильник уже установлен."); return; }
                    iceBox = true;
                    break;
                case BarAction.BuySprinkler:
                    if (sprinkler) { Notify("Кровавый спринклер уже установлен."); return; }
                    sprinkler = true; sprinklerCharged = true;
                    if (fireActive) fireLeft = 28f;
                    break;
                case BarAction.BuyDrain:
                    if (drainUpgrade) { Notify("Усиленный насос уже установлен."); return; }
                    drainUpgrade = true;
                    break;
            }
            money -= cost;
            Notify("Установлено • " + OfferDescription(item));
        }

        private void CleanBar()
        {
            if (money < 2) { Notify("Уборка стоит 2 жетона."); return; }
            money -= 2;
            barDamage = Mathf.Max(0, barDamage - 1);
            Notify("Кровавые пятна убраны. Стойка цела.");
        }

        private void SpawnTrader()
        {
            trader = new Trader { leavesAt = Time.time + 180f };
            trader.root = Instantiate(Resources.Load<GameObject>("PhysicalBar/PatronMale"),
                new Vector3(1.91f,0,.82f),Quaternion.identity);
            trader.root.name = "Зомби-торговец";

            TextMesh sign = CreateText("СТРАНСТВУЮЩИЙ ТОРГОВЕЦ\nКарточку на кассу → затем жетон", trader.root.transform,
                new Vector3(0f, 2.02f, 0f), 0.075f, 36, new Color(1f, 0.82f, 0.46f));
            sign.alignment = TextAlignment.Center;
            sign.GetComponent<BarLabelLayout>().width = 1.05f;
            foreach (var service in new[]{BarAction.BouncerService,BarAction.TitanService,BarAction.CourierService})
            {
                int slot = (int)service-(int)BarAction.BouncerService;
                var card = PhysicalBar.MakeProp(PropKind.Offer,new Vector3(1.65f+slot*.26f,1.26f,-.42f));
                card.transform.SetParent(trader.root.transform,true);
                card.offer=service;
                card.label=OfferDescription(service);
                var text=CreateText(new[]{"ОХРАНА · 12","ПОЛИС · 14","КУРЬЕР · 16"}[slot],card.transform,new Vector3(0,.07f,0),.012f,36,Color.white);
                text.GetComponent<BarLabelLayout>().width=.22f;
            }
            Notify("Для покупки положите карточку услуги на кассу, затем положите туда жетон.");
        }

        private void BuyService(BarAction service)
        {
            if (trader == null || Time.time >= trader.leavesAt) return;
            int price = service == BarAction.BouncerService ? 12 : service == BarAction.TitanService ? 14 : 16;
            if (money < price) { Notify($"Услуга стоит {price} жетонов."); return; }
            money -= price;
            if (service == BarAction.BouncerService) bouncerCharges += 2;
            else if (service == BarAction.TitanService) titanCharges += 2;
            else deliveryUntil = Mathf.Max(Time.time,deliveryUntil)+120f;
            Notify("Договор заключён • " + OfferDescription(service));
        }

        private void CloseTrader(bool dismissed)
        {
            if (trader == null) return;
            if (trader.root != null) Destroy(trader.root);
            trader = null;
            traderIn = Random.Range(42f, 58f);
            if (dismissed) Notify("Торговец поблагодарил за визит и ушёл.");
        }

        private void MakeHazardVisual(string label, Vector3 position, Color color)
        {
            bool fire = label == "ПОЖАР";
            if ((fire ? fireVisual : floodVisual) != null) return;
            GameObject hazard = new GameObject(label);
            hazard.transform.position = position;
            if (fire) fireVisual = hazard; else floodVisual = hazard;
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "Метка";
            marker.transform.SetParent(hazard.transform, false);
            marker.transform.localScale = Vector3.one * 0.38f;
            var markerMaterial = CreateMaterial(color);
            marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            TextMesh text = CreateText(label + "!", hazard.transform, new Vector3(0f, 0.55f, 0f), 0.1f, 48, color);
            text.alignment = TextAlignment.Center;
            BarTarget target = hazard.AddComponent<BarTarget>();
            target.action = fire ? BarAction.ExtinguishFire : BarAction.PumpFlood;
            target.displayLabel = label;
            SphereCollider collider = hazard.AddComponent<SphereCollider>();
            collider.radius = 0.6f;
            collider.isTrigger = true;
            hazard.AddComponent<BarHazardVisual>().Initialize(fire, markerMaterial);
        }

        private void DestroyHazard(string label)
        {
            bool fire = label == "ПОЖАР";
            GameObject hazard = fire ? fireVisual : floodVisual;
            if (fire) fireVisual = null; else floodVisual = null;
            if (hazard != null) Destroy(hazard);
        }

        public void RestartRound()
        {
            foreach (var guest in PhysicalPatron.All.ToArray()) if (guest.Dining) Destroy(guest.gameObject);
            Patron[] old = patrons.ToArray();
            for (int i = 0; i < old.Length; i++)
            {
                if (old[i].root != null) Destroy(old[i].root);
                if (old[i].serveTarget != null) Destroy(old[i].serveTarget.gameObject);
                if (old[i].fightTarget != null) Destroy(old[i].fightTarget.gameObject);
                if (old[i].harvestTarget != null) Destroy(old[i].harvestTarget.gameObject);
            }
            patrons.Clear();
            pendingSigns.Clear();
            helperArmReady = helperEyeReady = helperBloodReady = punchReady = 0f;
            CloseTrader(false);
            DestroyHazard("ПОЖАР");
            DestroyHazard("ПОТОП");
            blood = 2; eyes = 2; flesh = 2; bones = 0; money = 20;
            playerHealth = 3; barDamage = 0; servedCount = 0; qualityLevel = 0; strengthLevel = 0;
            rightArmDisabled = leftArmDisabled = eyeInjured = gameOver = fireActive = floodActive = false;
            iceBox = sprinkler = sprinklerCharged = drainUpgrade = false;
            ValveAngle = 0; bouncerCharges = titanCharges = 0; deliveryUntil = 0;
            readyDrink = "";
            eventIn = 120f;
            traderIn = 32f;
            guestIn = 0f;
            RemoveVignette();
            SpawnPatron(false);
            SpawnPatron(true);
            RefreshHud();
            if (Hud != null) Hud.Notify("Новая смена. Приготовьте коктейль по заказу клиента.");
        }

        private void RefreshHud()
        {
            if (Hud == null) return;
            StringBuilder builder = new StringBuilder();
            builder.Append("НЕКРО-ПАБ    ♥ ").Append(playerHealth).Append("\n");
            builder.Append("Кровь ").Append(blood).Append("   Глаза ").Append(eyes).Append("   Плоть ").Append(flesh).Append("   Кости ").Append(bones).Append("\n");
            builder.Append("Заказы: ");
            int guests = 0;
            for (int i = 0; i < patrons.Count; i++)
            {
                if (patrons[i].corpse) continue;
                if (guests++ > 0) builder.Append("  |  ");
                builder.Append(patrons[i].recipe).Append(patrons[i].angry ? " [БУЯНИТ]" : " [" + Mathf.CeilToInt(patrons[i].patience) + "с]");
            }
            if (guests == 0) builder.Append("ожидайте гостей");
            builder.Append("\nВ стакане: ").Append(string.IsNullOrEmpty(readyDrink) ? "пусто" : readyDrink + " · " + drinkQuality + "%");
            if (fireActive) builder.Append("\n🔥 ПОЖАР: потушить кровью до ").Append(Mathf.CeilToInt(fireLeft)).Append("с");
            if (floodActive) builder.Append("\n").Append(FloodInstruction);
            if (trader != null) builder.Append("\nТорговец уходит через ").Append(Mathf.CeilToInt(trader.leavesAt - Time.time)).Append("с");
            if (rightArmDisabled) builder.Append("\nПравая рука отключена");
            if (leftArmDisabled) builder.Append("\nЛевая рука отключена");
            if (eyeInjured) builder.Append("\nЗрение сужено");
            if (gameOver) builder.Append("\nСМЕНА ЗАКРЫТА");
            Hud.SetStatus(builder.ToString());
            Hud.SetMoney(money,playerHealth,bouncerCharges,titanCharges,Mathf.Max(0,Mathf.CeilToInt(deliveryUntil-Time.time)),trader == null ? 0 : Mathf.Max(1,Mathf.CeilToInt(trader.leavesAt-Time.time)));
        }

        private void Notify(string message)
        {
            if (Hud != null) Hud.Notify(message);
            Debug.Log("[НЕКРО-ПАБ] " + message);
        }

        private BarTarget CreateTarget(string label, BarAction action, string id, Vector3 position, Color color, Vector3 size)
        {
            GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);
            button.name = "Действие · " + label;
            button.transform.position = position;
            button.transform.localScale = size;
            Material material = CreateMaterial(color);
            button.GetComponent<Renderer>().material = material;
            BarTarget target = button.AddComponent<BarTarget>();
            target.action = action;
            target.subjectId = id;
            target.displayLabel = label;
            TextMesh text = CreateText(label, button.transform, new Vector3(0f, 0f, -0.51f), 0.04f, 32, Color.white);
            text.transform.localScale = new Vector3(0.04f / size.x, 0.04f / size.y, 0.04f / size.z);
            text.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var layout = text.GetComponent<BarLabelLayout>();
            layout.width = size.x * 0.88f;
            layout.height = size.y * 0.75f;
            text.alignment = TextAlignment.Center;
            return target;
        }

        private TextMesh CreateText(string value, Transform parent, Vector3 localPosition, float scale, int fontSize, Color color)
        {
            GameObject textObject = new GameObject(value);
            textObject.transform.SetParent(parent, false);
            textObject.transform.localPosition = localPosition;
            textObject.transform.localScale = Vector3.one * scale;
            TextMesh text = textObject.AddComponent<TextMesh>();
            text.text = value;
            text.fontSize = fontSize;
            text.characterSize = 1f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = color;
            text.fontStyle = FontStyle.Bold;
            textObject.AddComponent<BarLabelLayout>();
            return text;
        }

        private static Material CreateMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.color = color;
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.08f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.48f);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.48f);
            if (color.r > 0.8f && color.g < 0.55f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 1.35f);
            }
            if (color.a < 1f)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_ZWrite", 0f);
                material.renderQueue = 3000;
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            return material;
        }
    }
}



