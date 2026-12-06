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
                if (patron != null && patron.AcceptsOrders && patron.order == order)
                    return patron;
            return null;
        }
        public bool AcceptsOrders => !Chasing && !Dining && !Defeated && !Approaching;
        public string id;
        public bool giant;
        public int order;
        private Vector3 destination;
        public bool Approaching { get; private set; }

        public void Enter(Vector3 place, bool walk)
        {
            destination = place;
            var counter = GameObject.Find("CC0 Environment/Counter");
            clearance = counter && counter.TryGetComponent<BoxCollider>(out var box)
                ? box.bounds : new Bounds(new Vector3(0,.6f,-.22f), new Vector3(5.3f,1.2f,1.2f));
            clearance.Expand(2f * (giant ? .56f : .33f));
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

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }
        private void Start()
        {
            animator = GetComponentInChildren<Animator>();
            previousFootPosition = transform.position;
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
            if (Defeated || giant) return;
            Defeated = true;
            chasing = Approaching = false;
            // Sample the final pose to put the handle on the visible guest, even for
            // clips whose hips travel away from the prefab origin during the fall.
            animator = GetComponentInChildren<Animator>();
            animator.SetBool("Dead", true);
            animator.Play("Base Layer.Dead", 0, 1f);
            animator.Update(0f);
            animator.enabled = false;
            var bounds = new Bounds();
            bool first = true;
            var sample = new Mesh();
            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(sample);
                foreach (var point in sample.vertices)
                {
                    var local = transform.InverseTransformPoint(skin.transform.TransformPoint(point));
                    if (first) { bounds = new Bounds(local,Vector3.zero); first = false; }
                    else bounds.Encapsulate(local);
                }
            }
            Destroy(sample);
            GetComponent<CapsuleCollider>().enabled = false;
            var handle = gameObject.AddComponent<BoxCollider>();
            handle.center = bounds.center;
            handle.size = Vector3.Max(bounds.size,Vector3.one*.12f);
            var body = gameObject.AddComponent<Rigidbody>();
            body.mass = 4;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.position += Vector3.up * Mathf.Max(0,.015f-handle.bounds.min.y);
            var prop = gameObject.AddComponent<BarProp>();
            prop.kind = PropKind.DownedGuest;
            prop.label = "Поднесите гостя к подносу ингредиентов";
            previousFootPosition = transform.position;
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
        private Bounds clearance;

        private Vector3 RouteAroundCounter(Vector3 target)
        {
            Vector3 pos = transform.position;
            target.y = pos.y;
            float left = clearance.min.x, right = clearance.max.x;
            float front = clearance.max.z, back = clearance.min.z;
            // Keep the approach on the customer's side until the whole body clears the end.
            bool toBar = target.z < clearance.center.z;
            float near = toBar ? front : back;
            float far = toBar ? back : front;
            if (target.x > left && target.x < right)
                target.z = toBar ? Mathf.Min(target.z, back) : Mathf.Max(target.z, front);
            if (toBar ? pos.z <= back : pos.z >= front) return target;
            if (pos.x <= left || pos.x >= right)
            {
                if (pos.x <= left && target.x <= left || pos.x >= right && target.x >= right)
                    return target;
                return new Vector3(pos.x, pos.y, far);
            }
            float aisle = pos.x < clearance.center.x ? left - .08f : right + .08f;
            if (toBar ? pos.z < front : pos.z > back)
                return new Vector3(pos.x, pos.y, near);
            return new Vector3(aisle, pos.y, near);
        }

        public bool WithinReach
        {
            get
            {
                if (!Camera.main) return false;
                var player = Camera.main.transform.position;
                var pos = transform.position;
                player.y = pos.y;
                return Vector3.Distance(pos, player) < (giant ? 1.05f : .72f)
                    && Vector3.Distance(pos, RouteAroundCounter(player)) < (giant ? 1.05f : .72f);
            }
        }
        public void LeaveBar()
        {
            Dining = true;
            SetAngry(false);
            Approaching = false;
            order = -1;
            StartCoroutine(ExitHall());
        }
        private System.Collections.IEnumerator ExitHall()
        {
            var hall = new Vector3(transform.position.x, 0, 3.9f);
            while (transform.position.z < 3.85f)
            {
                Walk(RouteAroundCounter(hall), 1.9f);
                yield return null;
            }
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
            if (delta.sqrMagnitude < .0025f) { transform.position = target; return true; }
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
            if (Defeated) return;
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
                var target = RouteAroundCounter(Camera.main.transform.position);
                Walk(target,giant ? .95f : 1.55f);
            }
            else if (Approaching && !Defeated)
            {
                transform.position = Vector3.MoveTowards(transform.position, destination, Time.deltaTime * (giant ? .62f : .9f));
                Approaching = transform.position != destination;
            }
        }
    }
}
