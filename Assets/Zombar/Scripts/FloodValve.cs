using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Zombar
{
    public sealed class FloodValve : MonoBehaviour
    {
        private BarProp valve;
        private Transform wheel;
        private Light beacon;
        private TextMesh label;
        private BarHand previousHand;
        private Vector3 previousRadius;
        private bool wasFlooded;

        public void Install(BarProp prop)
        {
            valve = prop;
            foreach (Transform child in transform) child.gameObject.SetActive(false);
            transform.SetPositionAndRotation(new Vector3(-5.45f,1.24f,-4.02f),Quaternion.identity);
            valve.home = transform.position;
            valve.homeRotation = transform.rotation;
            valve.anchored = true;
            valve.ResetHome();
            var collider = GetComponent<BoxCollider>();
            collider.center = Vector3.zero;
            collider.size = new Vector3(.49f,.49f,.11f);
            var metal = GetComponentInChildren<Renderer>(true).sharedMaterial;
            var red = Resources.Load<Material>("PhysicalBar/BloodStream");
            wheel = new GameObject("Wheel").transform;
            wheel.SetParent(transform,false);
            void Rod(Transform parent, Vector3 a, Vector3 b, float diameter, Material material)
            {
                var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(rod.GetComponent<Collider>());
                rod.transform.SetParent(parent,false);
                rod.transform.localPosition = (a+b)*.5f;
                rod.transform.localRotation = Quaternion.FromToRotation(Vector3.up,b-a);
                rod.transform.localScale = new Vector3(diameter,(b-a).magnitude*.5f,diameter);
                rod.GetComponent<Renderer>().sharedMaterial = material;
            }
            Rod(transform,new Vector3(0,-1.24f,-.15f),new Vector3(0,.42f,-.15f),.11f,metal);
            Rod(transform,Vector3.back*.18f,Vector3.forward*.025f,.10f,metal);
            const int segments = 32;
            for (int i=0;i<segments;i++)
            {
                Vector3 a = Quaternion.AngleAxis(i*360f/segments,Vector3.forward)*Vector3.up*.225f;
                Vector3 b = Quaternion.AngleAxis((i+1)*360f/segments,Vector3.forward)*Vector3.up*.225f;
                Rod(wheel,a,b,.033f,red);
                if (i%8 == 0) Rod(wheel,Vector3.zero,a,.024f,metal);
            }
            beacon = new GameObject("Аварийная лампа").AddComponent<Light>();
            beacon.transform.SetParent(transform,false);
            beacon.transform.localPosition=Vector3.forward*.25f;
            beacon.color=new Color(.3f,.86f,1f);
            beacon.range=1.8f;
            beacon.enabled=false;
            var sign = new GameObject("Valve label");
            sign.transform.SetParent(transform,false);
            sign.transform.localPosition = new Vector3(0,.44f,.02f);
            sign.transform.localRotation = Quaternion.Euler(0,180,0);
            label = sign.AddComponent<TextMesh>();
            label.text = "ВЕНТИЛЬ";
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 48;
            label.characterSize = .007f;
        }

        private void LateUpdate()
        {
            var game = ZombieBarGame.Instance;
            if (!game || !label) return;
            beacon.enabled=game.FloodActive;
            if (game.FloodActive) beacon.intensity=2f+.6f*Mathf.Sin(Time.time*4);
            if (game.FloodActive)
            {
                var hand = valve.Holder;
                if (hand)
                {
                    Vector3 radius = Vector3.ProjectOnPlane(hand.transform.position-transform.position,Vector3.forward);
                    if (previousHand == hand)
                    {
                        float turn = 0;
                        if (!XRSettings.isDeviceActive && Mouse.current != null)
                            turn = Mouse.current.delta.ReadValue().x * .8f;
                        else if (radius.magnitude > .06f && previousRadius.magnitude > .06f)
                            turn = Vector3.SignedAngle(previousRadius,radius,Vector3.forward);
                        game.TurnValve(turn);
                        if (!game.FloodActive) hand.Pulse(.5f);
                    }
                    previousRadius = radius;
                }
                previousHand = hand;
                wheel.localRotation = Quaternion.AngleAxis(game.ValveAngle,Vector3.forward);
            }
            else previousHand = null;
            if (game.FloodActive || wasFlooded)
            {
                string instruction = game.FloodActive ? game.FloodInstruction : "ВЕНТИЛЬ";
                if (label.text != instruction) label.text = instruction;
            }
            wasFlooded = game.FloodActive;
        }
    }
}
