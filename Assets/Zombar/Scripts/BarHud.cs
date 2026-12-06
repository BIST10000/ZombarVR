using UnityEngine;

namespace Zombar
{
    // World-space UI is visible in both stereo eyes and in the desktop preview.
    public sealed class BarHud : MonoBehaviour
    {
        private GameObject menu, overlay;
        private RectTransform primary, secondary, quieter, louder;
        private UnityEngine.UI.Text volume;
        private bool stickHeld;
        private void Start()
        {
            AudioListener.volume = PlayerPrefs.GetInt("MasterVolume", 10) / 10f;
            if (gameObject.scene.name == "Death")
            {
                var sound = gameObject.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                sound.PlayOneShot(Resources.Load<ShiftMusic>("ShiftMusic").gameOver);
            }
            if (gameObject.scene.name == "MainMenu" || gameObject.scene.name == "Death")
                ShowMenu(Camera.main, gameObject.scene.name == "MainMenu");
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
        private UnityEngine.UI.RawImage corners, damageEdges;
        private int currentHealth = 3;

        private void CreateStatusVisuals(Camera camera)
        {
            var layer = new GameObject("Сигналы по краям",typeof(RectTransform),typeof(Canvas));
            layer.transform.SetParent(camera.transform,false);
            var canvas = layer.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + .02f;
            canvas.sortingOrder = -10;
            var image = new GameObject("Свечение",typeof(RectTransform),typeof(UnityEngine.UI.RawImage));
            corners = image.GetComponent<UnityEngine.UI.RawImage>();
            corners.rectTransform.SetParent(layer.transform,false);
            corners.rectTransform.anchorMin = Vector2.zero; corners.rectTransform.anchorMax = Vector2.one;
            corners.rectTransform.offsetMin = corners.rectTransform.offsetMax = Vector2.zero;
            corners.texture = Resources.Load<Texture2D>("PhysicalBar/CornerGlow");
            corners.raycastTarget = false;
            corners.color = Color.clear;
            damageEdges = Instantiate(corners, layer.transform, false);
            damageEdges.name = "Красное свечение по бокам";
            // Stretch the bottom row of the corner gradient vertically.
            float row = .5f / corners.texture.height;
            damageEdges.uvRect = new Rect(0f, row, 1f, 0f);
        }

        public void ShowMenu(Camera camera, bool main)
        {
            HideMenu();
            mainMenu = main;
            menuCamera = camera;
            if (overlay) overlay.SetActive(false);

            menu = new GameObject("Меню смены", typeof(RectTransform), typeof(Canvas));
            menu.transform.SetParent(camera.transform, false);
            menu.transform.localPosition = Vector3.forward * 1.15f;
            menu.transform.localScale = Vector3.one * .0012f;
            var canvas = menu.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            var title = Label(menu.transform, "Заголовок", Vector2.up * 85, new Vector2(560, 92), 42);
            title.text = main ? "НЕКРО-ПАБ" : "Бармена съели";
            title.font = Resources.Load<Font>("Fonts/DejaVuSerif-Bold");
            primary = MenuChoice(main ? "Начать смену" : "Начать заново", -12);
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

        }

        private void ReadMenu()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.RightHand);
            device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool a);
            device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool b);
            bool confirm = a || keyboard?.enterKey.isPressed == true;
            bool cancel = b || keyboard?.escapeKey.isPressed == true;
            bool start = confirm && !triggerHeld;
            bool back = cancel && !triggerHeld;
            triggerHeld = confirm || cancel;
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
            if (start) UnityEngine.SceneManagement.SceneManager.LoadScene("ZombieBar");

            else if (!mainMenu && back) UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }
        public void SetHealth(int health) => currentHealth = health;
        private UnityEngine.UI.Text message;
        private float messageUntil;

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
            CreateStatusVisuals(camera);
            message = Label(root.transform, "Событие", new Vector2(0, -360), new Vector2(770, 83), 25);
            message.color = new Color(1f, 0.82f, 0.46f);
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

        public void Notify(string value)
        {
            if (message == null) return;
            message.text = value;
            messageUntil = Time.unscaledTime + 5f;
        }
        private void Update()
        {
            if (menu) { ReadMenu(); return; }
            var game = ZombieBarGame.Instance;
            if (corners && game)
            {
                Color glow = Color.clear;
                if (game.FloodActive) glow += new Color(.12f,.58f,1f,.32f);
                if (game.FireActive) glow += new Color(1f,.32f,.03f,.32f);
                float intensity = currentHealth >= 3 ? 0f : currentHealth == 2
                    ? .29f + .07f * Mathf.Sin(Time.time * 3f)
                    : .65f + .21f * Mathf.Sin(Time.time * 6f);
                damageEdges.color = new Color(1f, .035f, .04f, intensity);
                corners.color = glow;
            }
            if (message != null) message.transform.parent.gameObject.SetActive(Time.unscaledTime < messageUntil);
        }
    }
}

