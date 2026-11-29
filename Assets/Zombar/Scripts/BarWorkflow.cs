using UnityEngine;

namespace Zombar
{
    public sealed class BarWorkflow : MonoBehaviour
    {
        private LineRenderer intake, handoff, hazardRing;
        private TextMesh hazardLabel;
        private Material markerMaterial;
        private int displayedFireSeconds = int.MinValue;
        private string fireWarning;

        private void Start()
        {
            var obj = new GameObject("Горловина загрузки");
            obj.transform.SetParent(PhysicalBar.Instance.shaker.transform, false);
            intake = obj.AddComponent<LineRenderer>();
            markerMaterial = new Material(Resources.Load<Material>("PhysicalBar/BloodStream"));
            markerMaterial.color = new Color(.3f, .9f, .65f);
            intake.sharedMaterial = markerMaterial;
            intake.useWorldSpace = false;
            intake.loop = true;
            intake.widthMultiplier = .006f;
            intake.positionCount = 48;
            for (int i = 0; i < 48; i++)
            {
                float angle = i * Mathf.PI * 2 / 48;
                intake.SetPosition(i, new Vector3(Mathf.Cos(angle)*.09f, .25f, Mathf.Sin(angle)*.09f));
            }
            handoff = Instantiate(intake, transform);
            handoff.name = "Место подачи бокала";
            handoff.transform.rotation = Quaternion.identity;
            handoff.enabled = false;
            hazardRing = Instantiate(intake,transform);
            hazardRing.name = "Цель аварийного действия";
            hazardRing.enabled = false;
            var marker = new GameObject("Подсказка у цели");
            marker.transform.SetParent(transform,false);
            hazardLabel = marker.AddComponent<TextMesh>();
            hazardLabel.anchor = TextAnchor.MiddleCenter;
            hazardLabel.fontSize = 48;
            hazardLabel.characterSize = .004f;
            hazardLabel.color = new Color(1,.88f,.55f);
            marker.SetActive(false);
        }

        private void LateUpdate()
        {
            var game = ZombieBarGame.Instance;
            var bar = PhysicalBar.Instance;
            var shaker = bar != null ? bar.shaker : null;
            if (game == null || game.Hud == null || shaker == null) return;
            var camera = Camera.main;
            intake.enabled = !game.GameOver && shaker.recipe < 0 && !shaker.IsHeld;
            int order = game.CurrentOrder;
            string title = order < 0 ? "Ожидайте гостя" : CocktailRecipes.Names[order];
            string step;
            var glass = BarProp.All.Find(p => p.kind == PropKind.Glass && p.recipe >= 0);
            var recipient = glass == null ? null : PhysicalPatron.FindRecipient(glass.recipe);
            handoff.enabled = !game.GameOver && recipient != null;
            if (recipient != null)
            {
                intake.enabled = false;
                handoff.transform.position = recipient.ReceivePosition - Vector3.up * .33f;
                order = glass.recipe;
                title = CocktailRecipes.Names[order];
            }
            if (game.GameOver) step = "Смена окончена. Возьмите колокольчик и встряхните.";
            else if (game.FireActive) step = game.FireInstruction;
            else if (bar.Mixer.Running) step = "Миксер работает. Подождите готовности.";
            else if (glass != null) step = recipient == null ? "Сейчас такой напиток никто не заказывал" :
                recipient.transform.position.x < 0 ? "Отпустите бокал в кольце слева" : "Отпустите бокал в кольце справа";
            else if (shaker.recipe >= 0) step = "Поднесите пустой бокал справа к чаше.";
            else if (order >= 0 && shaker.extra == CocktailRecipes.Extra(order) && CocktailRecipes.Portions[order] == new Vector3Int(shaker.blood, shaker.eyes, shaker.flesh))
                step = "Чашу в гнездо. Нажмите кнопку миксера.";
            else if (order >= 0 && (shaker.blood > CocktailRecipes.Portions[order].x ||
                shaker.eyes > CocktailRecipes.Portions[order].y || shaker.flesh > CocktailRecipes.Portions[order].z))
                step = "Лишний ингредиент.\nНаклоните шейкер над сливом справа.";
            else step = "Добавьте ингредиенты в кольцо чаши.";
            var guest = recipient != null ? recipient : PhysicalPatron.FindRecipient(order);
            string station = guest == null ? "НЕКРО-ПАБ" : guest.transform.position.x < 0 ? "ЗАКАЗ   /   СЛЕВА" : "ЗАКАЗ   /   СПРАВА";
            var portions = new Vector3Int(shaker.blood, shaker.eyes, shaker.flesh);
            int stage = glass != null || shaker.recipe >= 0 ? 2 : order >= 0 && portions == CocktailRecipes.Portions[order] ? 1 : 0;
            if (!game.GameOver && (game.FireActive || game.FloodActive))
            {
                bool fire = game.FireActive;
                if (fire && displayedFireSeconds != game.FireSeconds)
                {
                    displayedFireSeconds = game.FireSeconds;
                    fireWarning = $"ПОЖАР • {displayedFireSeconds} с";
                }
                string warning = fire ? fireWarning : "ПОТОП";
                string detail = fire ? (game.SprinklerInstalled ? "Спринклер • ущерб 3 жет." : "Ущерб при просрочке • 6 жет.") : "Терпение убывает вдвое быстрее";
                string action = fire ? game.FireInstruction : (UnityEngine.XR.XRSettings.isDeviceActive ? "Возьмите обод и вращайте по часовой." : "Зажмите ЛКМ на ободе, ведите мышь вправо.");
                var bottle = BarProp.All.Find(p=>p.kind==PropKind.BloodBottle);
                var valve = BarProp.All.Find(p=>p.kind==PropKind.Pump);
                Vector3 target = valve ? valve.home : transform.position;
                string caption = "ВЕНТИЛЬ";
                if (fire && bottle)
                {
                    if (!bottle.IsHeld)
                    {
                        target = bottle.transform.position + Vector3.up*.1f;
                        caption = "1 • ВОЗЬМИТЕ ФЛЯГУ";
                        action = "Возьмите отмеченную флягу с кровью.";
                    }
                    else if (!game.HasBlood && bar.helper)
                    {
                        target = bar.helper.position + Vector3.up*1.1f;
                        caption = "ПОПОЛНИТЕ КРОВЬ";
                    }
                    else { target = ZombieBarGame.FirePosition+Vector3.up*.25f; caption = "2 • ПОДНЕСИТЕ ФЛЯГУ"; }
                }
                intake.enabled = handoff.enabled = false;
                hazardRing.enabled = true;
                hazardRing.transform.localScale = Vector3.one*(fire && bottle && bottle.IsHeld ? 2.3f : 1.4f);
                hazardRing.transform.position = target-Vector3.up*.25f*hazardRing.transform.localScale.y;
                if (!hazardLabel.gameObject.activeSelf) hazardLabel.gameObject.SetActive(true);
                hazardLabel.transform.position = target+Vector3.up*.32f;
                if (camera) hazardLabel.transform.rotation = Quaternion.LookRotation(hazardLabel.transform.position-camera.transform.position);
                if (hazardLabel.text != caption) hazardLabel.text = caption;
                if (fire && game.AutoSuppression) action = "Спринклер тушит огонь резервной кровью.";
                game.Hud.SetWorkflow(fire ? "АВАРИЯ" : detail,warning,fire ? detail : game.FloodInstruction,action,-1);
                return;
            }
            hazardRing.enabled = false;
            if (hazardLabel.gameObject.activeSelf) hazardLabel.gameObject.SetActive(false);
            var offer = BarProp.All.Find(p=>p.kind==PropKind.Offer && p.IsHeld);
            if (!offer) offer = bar.CheckoutOffer;
            if (!offer && camera)
            {
                var view=camera.transform;
                float best=.985f;
                foreach(var item in BarProp.All)
                {
                    if(item.kind!=PropKind.Offer) continue;
                    Vector3 delta=item.transform.position-view.position;
                    float alignment=Vector3.Dot(view.forward,delta.normalized);
                    if(delta.sqrMagnitude<3f && alignment>best) { best=alignment; offer=item; }
                }
            }
            if (offer) { game.Hud.SetWorkflow("ЛАВКА",game.Installed(offer.offer) ? "Уже установлено" : "Улучшение",game.OfferDescription(offer.offer),"Товар в лоток, затем положите жетон.",-1); return; }
            game.Hud.SetWorkflow(station, title, CocktailRecipes.Formula(order), step, stage);
        }

        private void OnDestroy() { if (markerMaterial != null) Destroy(markerMaterial); }
    }
}


