using UnityEngine;

namespace Zombar
{
    public sealed class BarWorkflow : MonoBehaviour
    {
        private LineRenderer intake, handoff, secondHandoff, hazardRing;
        private TextMesh hazardLabel;
        private Material markerMaterial;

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
            secondHandoff = Instantiate(handoff,transform);
            secondHandoff.name = "Второе место подачи";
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
            var glass = BarProp.All.Find(p => p.kind == PropKind.Glass && p.recipe >= 0 && p.IsHeld)
                ?? BarProp.All.Find(p => p.kind == PropKind.Glass && p.recipe >= 0 && PhysicalPatron.FindRecipient(p.recipe));
            var recipient = PhysicalPatron.FindRecipient(glass ? glass.recipe : shaker.recipe);
            handoff.enabled = !game.GameOver && recipient != null;
            secondHandoff.enabled = false;
            if (recipient != null)
            {
                intake.enabled = false;
                handoff.transform.position = recipient.ReceivePosition - handoff.transform.TransformVector(Vector3.up * .25f);
                foreach (var other in PhysicalPatron.All)
                    if (other != recipient && other.AcceptsOrders && other.order == recipient.order)
                    {
                        secondHandoff.enabled = !game.GameOver;
                        secondHandoff.transform.position = other.ReceivePosition - secondHandoff.transform.TransformVector(Vector3.up*.25f);
                        break;
                    }
            }
            if (!game.GameOver && (game.FireActive || game.FloodActive))
            {
                bool fire = game.FireActive;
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
                    }
                    else if (!game.HasBlood && bar.helper)
                    {
                        target = bar.helper.position + Vector3.up*1.1f;
                        caption = "ПОПОЛНИТЕ КРОВЬ";
                    }
                    else { target = ZombieBarGame.FirePosition+Vector3.up*.25f; caption = "2 • ПОДНЕСИТЕ ФЛЯГУ"; }
                }
                intake.enabled = false;
                hazardRing.enabled = true;
                hazardRing.transform.localScale = Vector3.one*(fire && bottle && bottle.IsHeld ? 2.3f : 1.4f);
                hazardRing.transform.position = target-Vector3.up*.25f*hazardRing.transform.localScale.y;
                if (!hazardLabel.gameObject.activeSelf) hazardLabel.gameObject.SetActive(true);
                hazardLabel.transform.position = target+Vector3.up*.32f;
                if (camera) hazardLabel.transform.rotation = Quaternion.LookRotation(hazardLabel.transform.position-camera.transform.position);
                if (hazardLabel.text != caption) hazardLabel.text = caption;
                return;
            }
            hazardRing.enabled = false;
            if (hazardLabel.gameObject.activeSelf) hazardLabel.gameObject.SetActive(false);
        }

        private void OnDestroy() { if (markerMaterial != null) Destroy(markerMaterial); }
    }
}


