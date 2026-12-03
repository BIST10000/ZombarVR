using UnityEngine;

namespace Zombar
{
    // World-space UI is visible in both stereo eyes and in the desktop preview.
    public sealed class BarHud : MonoBehaviour
    {
        private GameObject menu, overlay, wall;
        private RectTransform primary, secondary, quieter, louder;
        private UnityEngine.UI.Text volume;
        private bool stickHeld;
        private void Start()
        {
            AudioListener.volume = PlayerPrefs.GetInt("MasterVolume", 10) / 10f;
            if (gameObject.scene.name == "MainMenu") ShowMenu(Camera.main, true);
        }
        private void ChangeVolume(int delta)
        {
            int value = Mathf.Clamp(Mathf.RoundToInt(AudioListener.volume * 10) + delta, 0, 10);
            AudioListener.volume = value / 10f;
            volume.text = $"Звук  {value * 10}%";
            PlayerPrefs.SetInt("MasterVolume", value);
            PlayerPrefs.Save();
        }
        private Camera menuCamera;
        private bool mainMenu, triggerHeld;
        private UnityEngine.UI.Text balance, vitality;

        public void ShowMenu(Camera camera, bool main)
        {
            HideMenu();
            mainMenu = main;
            menuCamera = camera;
            if (overlay) overlay.SetActive(false);
            if (wall) wall.SetActive(false);
            menu = new GameObject("Меню смены", typeof(RectTransform), typeof(Canvas));
            menu.transform.SetParent(camera.transform, false);
            menu.transform.localPosition = Vector3.forward * 1.15f;
            menu.transform.localScale = Vector3.one * .0012f;
            var canvas = menu.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            var title = Label(menu.transform, "Заголовок", Vector2.up * 85, new Vector2(560, 92), 42);
            title.text = main ? "НЕКРО-ПАБ" : "Вы погибли";
            title.font = Resources.Load<Font>("Fonts/DejaVuSerif-Bold");
            primary = MenuChoice(main ? "Начать смену" : "Повторить", -12);
            secondary = main ? null : MenuChoice("В главное меню", -76);
            if (main)
            {
                quieter = MenuChoice("−", -80);
                louder = MenuChoice("+", -80);
                quieter.sizeDelta = louder.sizeDelta = new Vector2(70, 50);
                quieter.anchoredPosition += Vector2.left * 136;
                louder.anchoredPosition += Vector2.right * 136;
                volume = Label(menu.transform, "Громкость", Vector2.down * 80, new Vector2(195,50), 22);
                volume.text = $"Звук  {Mathf.RoundToInt(AudioListener.volume * 100)}%";
            }
            var help = Label(menu.transform, "Управление", Vector2.down * 150, new Vector2(560, 60), 17);
            help.text = main ? "Начать — Enter / A\nЗвук — стрелки или правый стик" : "Повторить — Enter / A     Меню — Esc / B";
            triggerHeld = true;
        }

        private RectTransform MenuChoice(string caption, float y)
        {
            var label = Label(menu.transform, caption, Vector2.up * y, new Vector2(340, 54), 25);
            label.text = caption;
            label.color = new Color32(246, 202, 132, 255);
            return (RectTransform)label.transform.parent;
        }

        public void HideMenu()
        {
            if (menu) { menu.SetActive(false); Destroy(menu); menu = null; }
            if (overlay) overlay.SetActive(true);
            if (wall) wall.SetActive(true);
        }

        private void ReadMenu()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.RightHand);
            device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool a);
            device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool b);
            bool start = a && !triggerHeld || keyboard != null && keyboard.enterKey.wasPressedThisFrame;
            bool back = b && !triggerHeld || keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            triggerHeld = a || b;
            if (mainMenu)
            {
                device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 stick);
                if (keyboard?.leftArrowKey.wasPressedThisFrame == true || !stickHeld && stick.x < -.6f) ChangeVolume(-1);
                if (keyboard?.rightArrowKey.wasPressedThisFrame == true || !stickHeld && stick.x > .6f) ChangeVolume(1);
                stickHeld = Mathf.Abs(stick.x) > .4f;
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                var point = mouse.position.ReadValue();
                if (mainMenu && RectTransformUtility.RectangleContainsScreenPoint(quieter, point, menuCamera)) ChangeVolume(-1);
                if (mainMenu && RectTransformUtility.RectangleContainsScreenPoint(louder, point, menuCamera)) ChangeVolume(1);
                start |= RectTransformUtility.RectangleContainsScreenPoint(primary, point, menuCamera);
                back |= secondary && RectTransformUtility.RectangleContainsScreenPoint(secondary, point, menuCamera);
            }
            if (start && mainMenu) UnityEngine.SceneManagement.SceneManager.LoadScene("ZombieBar");
            else if (start) ZombieBarGame.Instance.BeginShift();
            else if (!mainMenu && back) ZombieBarGame.Instance.SetMenu(true);
        }
        public void SetMoney(int value,int health,int guard,int policy,int delivery,int merchant)
        {
            vitality.text = $"ХП  {health} / 3";
            vitality.color = health <= 1 ? new Color32(255, 108, 92, 255) : new Color32(240, 218, 180, 255);
            balance.text = $"{value} ЖЕТОНОВ\nОхрана {guard}   •   Полис {policy}   •   Курьер {delivery/60}:{delivery%60:00}" +
                (merchant > 0 ? $"\nТорговец у стойки {merchant/60}:{merchant%60:00}" : "");
        }
        private UnityEngine.UI.Text status;
        private UnityEngine.UI.Text message;
        private UnityEngine.UI.Text hint;
        private float messageUntil;
        private UnityEngine.UI.Text ticketTitle, ticketRecipe, ticketAction, ticketStation;
        private RectTransform ticket;
        private UnityEngine.UI.Text ticketStages;
        private int displayedStage = int.MinValue;

        public void Initialize(Camera camera)
        {
            var root = new GameObject("Интерфейс бармена", typeof(RectTransform), typeof(Canvas));
            overlay = root;
            root.transform.SetParent(camera.transform, false);
            root.transform.localPosition = new Vector3(0, 0, .85f);
            root.transform.localScale = Vector3.one * .00080f;
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1000, 650);
            vitality = Label(root.transform, "Здоровье", new Vector2(-270,-230), new Vector2(158,55), 28);
            balance = Label(root.transform,"Кошелёк",new Vector2(270, -230),new Vector2(445,100),21);
            balance.color = new Color32(236,192,122,255);
            status = Label(root.transform, "Смена", new Vector2(0, 240), new Vector2(960, 175), 23);
            status.resizeTextForBestFit = true;
            status.resizeTextMinSize = 16;
            status.resizeTextMaxSize = 23;
            var ledger = new GameObject("Счёт и запасы на стене", typeof(RectTransform), typeof(Canvas));
            wall = ledger;
            ledger.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ledger.GetComponent<Canvas>().worldCamera = camera;
            ledger.transform.position = new Vector3(0, 2.5f, 1.6f);
            ledger.transform.localScale = Vector3.one * 0.0015f;
            var panel = status.transform.parent.GetComponent<RectTransform>();
            panel.SetParent(ledger.transform, false);
            panel.anchoredPosition = Vector2.zero;
            var slip = new GameObject("Чек заказа", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            ticket = slip.GetComponent<RectTransform>();
            ticket.SetParent(root.transform, false);
            ticket.anchoredPosition = new Vector2(-555, 376);
            ticket.sizeDelta = new Vector2(500, 246);
            var paper = slip.GetComponent<UnityEngine.UI.RawImage>();
            paper.texture = Resources.Load<Texture2D>("PhysicalBar/OrderSlip");
            paper.raycastTarget = false;
            var ink = new Color32(246, 237, 215, 255);
            var stamp = new Color32(236, 192, 122, 255);
            ticketStation = SlipLine("Место подачи", 8, 27, 19, stamp, FontStyle.Bold);
            ticketTitle = SlipLine("Коктейль", 45, 49, 40, ink, FontStyle.Bold);
            ticketRecipe = SlipLine("Состав", 100, 34, 27, ink, FontStyle.Normal);
            ticketAction = SlipLine("Следующее действие", 176, 59, 24, stamp, FontStyle.Bold);
            ticketStages = SlipLine("Стадия заказа", 146, 26, 18, ink, FontStyle.Bold);
            message = Label(root.transform, "Событие", new Vector2(0, -360), new Vector2(770, 83), 25);
            message.color = new Color(1f, 0.82f, 0.46f);
            hint = Label(root.transform, "Действие", new Vector2(0, -444), new Vector2(870, 62), 21);
        }

        private UnityEngine.UI.Text SlipLine(string name, int top, int height, int size, Color tint, FontStyle style)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Text));
            var rect = obj.GetComponent<RectTransform>();
            rect.SetParent(ticket, false);
            rect.anchorMin = new Vector2(0,1);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f,1);
            rect.sizeDelta = new Vector2(-42,height);
            rect.anchoredPosition = new Vector2(0,-top);
            var line = obj.GetComponent<UnityEngine.UI.Text>();
            line.font = Resources.Load<Font>("Fonts/DejaVuSansMono");
            line.fontSize = size;
            line.fontStyle = style;
            line.color = tint;
            line.alignment = TextAnchor.MiddleLeft;
            line.raycastTarget = false;
            line.resizeTextForBestFit = true;
            line.resizeTextMinSize = size - 5;
            line.resizeTextMaxSize = size;
            return line;
        }

        private static UnityEngine.UI.Text Label(Transform parent, string name, Vector2 position, Vector2 size, int fontSize)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            panel.transform.SetParent(parent, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var background = panel.GetComponent<UnityEngine.UI.Image>();
            background.color = new Color(.065f,.057f,.049f,.94f);
            background.raycastTarget = false;
            var child = new GameObject("Текст", typeof(RectTransform), typeof(UnityEngine.UI.Text));
            child.transform.SetParent(panel.transform, false);
            var textRect = child.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12, 8);
            textRect.offsetMax = new Vector2(-12, -8);
            var text = child.GetComponent<UnityEngine.UI.Text>();
            text.font = Resources.Load<Font>("Fonts/DejaVuSansMono");
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.8f, 1f, 0.92f);
            text.raycastTarget = false;
            return text;
        }

        public void SetWorkflow(string station, string title, string recipe, string action, int stage)
        {
            if (ticket == null) return;
            if (ticketStation.text != station) ticketStation.text = station;
            if (ticketTitle.text != title) ticketTitle.text = title;
            if (ticketRecipe.text != recipe) ticketRecipe.text = recipe;
            if (ticketAction.text != action) ticketAction.text = action;
            if (displayedStage == stage) return;
            displayedStage = stage;
            if (stage < 0) { ticketStages.text = ""; return; }
            const string muted = "#A8B4B0";
            const string active = "#FFE0A1";
            ticketStages.text = $"<color={(stage==0?active:muted)}>Состав</color>   ›   <color={(stage==1?active:muted)}>Миксер</color>   ›   <color={(stage==2?active:muted)}>Подача</color>";
        }
        public void SetStatus(string value) { if (status != null) status.text = value; }
        public void SetHint(string value) { if (hint != null) hint.text = value; }
        public void Notify(string value)
        {
            if (message == null) return;
            message.text = value;
            messageUntil = Time.unscaledTime + 5f;
        }
        private void Update()
        {
            if (menu) { ReadMenu(); return; }
            if (hint != null) hint.transform.parent.gameObject.SetActive(Time.timeSinceLevelLoad < 12f);
            if (message != null) message.transform.parent.gameObject.SetActive(Time.unscaledTime < messageUntil);
        }
    }
}

