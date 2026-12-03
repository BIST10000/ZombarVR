using System.Collections.Generic;
using UnityEngine;

namespace Zombar
{
    public sealed class PhysicalPatron : MonoBehaviour
    {
        public static readonly List<PhysicalPatron> All = new List<PhysicalPatron>();

        internal static PhysicalPatron FindRecipient(int order)
        {
            if (order < 0) return null;
            foreach (var patron in All)
                if (patron != null && !patron.Chasing && !patron.Dining && !patron.Defeated && !patron.Approaching && patron.order == order)
                    return patron;
            return null;
        }
        public string id;
        public bool giant;
        public int order;
        private Vector3 destination;
        public bool Approaching { get; private set; }

        public void Enter(Vector3 place, bool walk)
        {
            destination = place;
            Approaching = walk;
            if (walk) transform.position = place + Vector3.forward * 3.8f;
            var body = gameObject.AddComponent<CapsuleCollider>();
            body.height = giant ? 2.85f : 1.68f;
            body.radius = giant ? .46f : .23f;
            body.center = Vector3.up * (body.height / 2);
        }

        public bool Defeated { get; private set; }
        private Animator animator;
        private float harvest;
        private bool harvested;
        private Vector3 originalPosition;
        private Quaternion originalRotation;

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }
        private void Start()
        {
            animator = GetComponentInChildren<Animator>();
            previousFootPosition = transform.position;
            originalPosition = transform.position;
            originalRotation = transform.rotation;
        }
        public Vector3 ReceivePosition => chasing ? transform.position + Vector3.up * 1.3f : new Vector3(transform.position.x, 1.3f, 0.05f);
        public bool IntersectsStrike(Vector3 from, Vector3 to)
        {
            // The titan's chest is reachable even when its head is above the player.
            Vector3 head = transform.position + Vector3.up * (giant ? 1.65f : 1.55f) + Vector3.back * (giant ? .35f : .18f);
            Vector3 segment = to - from;
            float t = segment.sqrMagnitude < 0.00001f ? 0 : Mathf.Clamp01(Vector3.Dot(head - from, segment) / segment.sqrMagnitude);
            return Vector3.Distance(from + segment * t, head) < (giant ? .55f : .32f);
        }
        public void Punch() { ZombieBarGame.Instance?.PhysicalPunch(id); }
        public void SetAngry(bool angry) { chasing = angry; if (angry) Approaching = false; if (animator != null) animator.SetBool("Angry", angry); }
        public void Defeat()
        {
            Defeated = true;
            previousFootPosition = transform.position;
            originalPosition = transform.position;
            originalRotation = transform.rotation;
            if (animator != null) animator.SetBool("Dead", true);
        }
        public void Cut(float distance)
        {
            if (!Defeated || harvested) return;
            harvest += distance;
            if (harvest < 0.45f) return;
            harvested = true;
            var bar = PhysicalBar.Instance;
            ZombieBarGame.Instance?.PhysicalHarvest(id);
            if (bar != null) { bar.SpawnIngredient(PropKind.Flesh, ReceivePosition); bar.SpawnIngredient(PropKind.Eye, ReceivePosition + Vector3.right * 0.12f); }
        }
        public bool Chasing => chasing;
        public bool Dining { get; private set; }
        private bool chasing, seated;
        private Vector3 previousFootPosition;
        private bool walking;
        private float seatX;
        private Transform drink;
        public bool WithinReach => Camera.main && Vector2.Distance(new Vector2(transform.position.x,transform.position.z),
            new Vector2(Camera.main.transform.position.x,Camera.main.transform.position.z)) < (giant ? 1.05f : .72f);
        public void LeaveBar()
        {
            Dining = true;
            chasing = Approaching = false;
            order = -1;
            StartCoroutine(ExitHall());
        }
        private System.Collections.IEnumerator ExitHall()
        {
            if (transform.position.z < .4f)
            {
                float aisle = destination.x < 0 ? -3.22f : 3.22f;
                while (!Walk(new Vector3(aisle,0,transform.position.z),1.9f)) yield return null;
            }
            while (!Walk(new Vector3(transform.position.x,0,3.9f),1.5f)) yield return null;
            while (!Walk(new Vector3(5.45f,0,5.72f),1.5f)) yield return null;
            Destroy(gameObject);
        }

        public void TakeDrink()
        {
            Dining = true;
            chasing = false;
            order = -1;
            Approaching = false;
            StartCoroutine(VisitTable());
        }
        private bool Walk(Vector3 target, float speed)
        {
            target.y = transform.position.y;
            var delta = target-transform.position;
            if (delta.sqrMagnitude < .0025f) return true;
            transform.rotation = Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(-delta),Time.deltaTime*230);
            transform.position = Vector3.MoveTowards(transform.position,target,speed*Time.deltaTime);
            return false;
        }
        private System.Collections.IEnumerator VisitTable()
        {
            while (seatX == 0)
            {
                foreach (float x in new[]{-3.25f,3.25f})
                    if (!All.Exists(p=>p != this && p.seatX == x)) { seatX=x; break; }
                if (seatX == 0) yield return null;
            }
            animator = GetComponentInChildren<Animator>();
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            animator.SetBool("Angry",false);
            drink = PhysicalBar.MakeVisual("Glass",hand,Vector3.one,Color.white).transform;
            var cupBounds=drink.GetComponentInChildren<Renderer>().bounds;
            drink.localScale *= .18f / Mathf.Max(.001f,cupBounds.size.y);
            while (!Walk(new Vector3(seatX,0,1.12f),1f)) yield return null;
            while (!Walk(new Vector3(seatX,0,2.48f),1f)) yield return null;
            transform.rotation = Quaternion.Euler(0,180,0);
            transform.position += Vector3.down*(giant ? .75f : .42f);
            seated=true;
            yield return new WaitForSeconds(6);
            seated=false;
            transform.position = new Vector3(seatX,0,2.48f);
            float aisle = seatX+1.15f;
            seatX=0;
            while (!Walk(new Vector3(aisle,0,2.45f),1f)) yield return null;
            while (!Walk(new Vector3(aisle,0,4.3f),1f)) yield return null;
            while (!Walk(new Vector3(5.45f,0,5.72f),1f)) yield return null;
            Destroy(gameObject);
        }
        private void AimBone(HumanBodyBones bone, HumanBodyBones child, Vector3 direction)
        {
            var joint=animator.GetBoneTransform(bone);
            var tip=animator.GetBoneTransform(child);
            if (joint && tip) joint.rotation=Quaternion.FromToRotation(tip.position-joint.position,direction)*joint.rotation;
        }
        private void LateUpdate()
        {
            float distance = Vector3.Distance(previousFootPosition, transform.position);
            previousFootPosition = transform.position;
            bool moving = distance > .00001f && !seated && !Defeated;
            if (animator && moving != walking)
            {
                walking = moving;
                animator.CrossFadeInFixedTime(moving ? "Walk" : Defeated ? "Dead" : chasing ? "Attack" : "Idle", .15f);
            }
            if (animator) animator.speed = moving ? Mathf.Clamp(distance / Mathf.Max(.0001f, Time.deltaTime) / (giant ? 1.4f : .95f), .4f, 2f) : 1f;
            if (!seated) return;
            for (int leg=0; leg<2; leg++)
            {
                bool left=leg == 0;
                var knee=left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg;
                AimBone(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg,knee,Vector3.forward);
                AimBone(knee,left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot,Vector3.down);
            }
            float sip=(1+Mathf.Sin(Time.time*2.1f))*.5f;
            AimBone(HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,Vector3.forward+Vector3.down*.6f);
            AimBone(HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,Vector3.Lerp(Vector3.forward,Vector3.up+Vector3.back*.45f,sip));
            drink.rotation=Quaternion.Euler(-35*sip,0,0);
        }
        private void Update()
        {
            if (Dining) return;
            if (chasing && !Defeated && Camera.main && !WithinReach)
            {
                var target=Camera.main.transform.position;
                var pos=transform.position;
                float aisle=destination.x < 0 ? -3.22f : 3.22f;
                if (pos.z > -1.25f && target.z < -.65f)
                    target = pos.z > .42f && Mathf.Abs(pos.x-aisle) > .08f ? new Vector3(aisle,0,.55f) : new Vector3(aisle,0,-1.38f);
                Walk(target,giant ? .95f : 1.55f);
            }
            else if (Approaching && !Defeated)
            {
                transform.position = Vector3.MoveTowards(transform.position, destination, Time.deltaTime * (giant ? .62f : .9f));
                Approaching = transform.position != destination;
            }
            if (Defeated)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, originalRotation * Quaternion.Euler(-65, 0, 10), Time.deltaTime * 3f);
                transform.position = Vector3.Lerp(transform.position, originalPosition + Vector3.up * .45f, Time.deltaTime * 2f);
            }
        }
    }
}
