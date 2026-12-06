using System.Collections.Generic;
using UnityEngine;

namespace Zombar
{
    // Keep the grab targets in the animated pose, including when physics is paused.
    public sealed class DonorParts : MonoBehaviour
    {
        private BarProp arm, eye;
        private Transform wrist, head;
        private Vector3 eyeOffset;
        private readonly List<ArmSurface> surfaces = new List<ArmSurface>();

        private sealed class ArmSurface
        {
            public SkinnedMeshRenderer skin;
            public Mesh intact, remaining;
            public int[][] triangles;
        }

        public void Bind(Transform donor, BarProp armTarget, BarProp eyeTarget)
        {
            arm = armTarget;
            eye = eyeTarget;
            var animator = donor.GetComponentInChildren<Animator>();
            wrist = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            var socket = animator.GetBoneTransform(HumanBodyBones.LeftEye);
            if (socket) head = socket;
            else eyeOffset = new Vector3(-.034f, .075f, .075f);
            var shoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            foreach (var skin in donor.GetComponentsInChildren<SkinnedMeshRenderer>())
                PrepareSurface(skin, shoulder);
            arm.attachedLimb = null;
            foreach (Transform child in arm.transform) child.gameObject.SetActive(false);
            var box = arm.GetComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = Vector3.one * .12f;
            eye.GetComponent<BoxCollider>().center = Vector3.zero;
            eye.GetComponent<BoxCollider>().size = Vector3.one * .045f;
            var visual = eye.transform.Find("Donor eye");
            if (visual)
            {
                visual.localPosition = Vector3.zero;
                var renderers = visual.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    var bounds = renderers[0].bounds;
                    foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                    visual.position += eye.transform.position - bounds.center;
                }
            }
            eye.Body.interpolation = RigidbodyInterpolation.None;
            eye.transform.SetParent(head,true);
            LateUpdate();
        }

        private void PrepareSurface(SkinnedMeshRenderer skin, Transform shoulder)
        {
            var mesh = skin.sharedMesh;
            var bones = skin.bones;
            var limb = System.Array.ConvertAll(bones, bone => bone && bone.IsChildOf(shoulder));
            var weights = mesh.boneWeights;
            var scores = new float[weights.Length];
            for (int i = 0; i < scores.Length; i++)
            {
                var w = weights[i];
                scores[i] = (limb[w.boneIndex0] ? w.weight0 : 0) + (limb[w.boneIndex1] ? w.weight1 : 0)
                    + (limb[w.boneIndex2] ? w.weight2 : 0) + (limb[w.boneIndex3] ? w.weight3 : 0);
            }
            var part = new ArmSurface { skin = skin, intact = mesh, triangles = new int[mesh.subMeshCount][] };
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var indices = mesh.GetTriangles(sub);
                var body = new List<int>();
                var sleeve = new List<int>();
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var dest = scores[indices[i]] + scores[indices[i+1]] + scores[indices[i+2]] >= 1.5f ? sleeve : body;
                    dest.Add(indices[i]); dest.Add(indices[i+1]); dest.Add(indices[i+2]);
                }
                part.triangles[sub] = sleeve.ToArray();
                if (sleeve.Count == 0) continue;
                if (!part.remaining) part.remaining = Instantiate(mesh);
                part.remaining.SetTriangles(body, sub, false);
            }
            if (part.remaining) surfaces.Add(part);
        }

        private void LateUpdate()
        {
            if (!wrist) return;
            Follow(arm, wrist.position, wrist.rotation);
            if (!eye.IsHeld && eye.transform.parent != head) eye.transform.SetParent(head,true);
            Follow(eye, head.TransformPoint(eyeOffset), head.rotation);
        }

        private static void Follow(BarProp prop, Vector3 position, Quaternion rotation)
        {
            prop.home = position;
            prop.homeRotation = rotation;
            if (prop.IsHeld) return;
            prop.Body.position = position;
            prop.Body.rotation = rotation;
            prop.transform.SetPositionAndRotation(position, rotation);
        }

        public void DetachArm(BarProp ingredient)
        {
            foreach (Transform child in ingredient.transform) child.gameObject.SetActive(false);
            var bounds = new Bounds(Vector3.zero, Vector3.one * .04f);
            foreach (var part in surfaces)
            {
                var baked = new Mesh();
                part.skin.BakeMesh(baked);
                var points = baked.vertices;
                var visual = new GameObject("Рука донора", typeof(MeshFilter), typeof(MeshRenderer));
                visual.transform.SetParent(part.skin.transform, false);
                visual.transform.SetParent(ingredient.transform, true);
                visual.transform.position += ingredient.transform.position - wrist.position;
                for (int sub = 0; sub < part.triangles.Length; sub++)
                {
                    baked.SetTriangles(part.triangles[sub], sub, false);
                    foreach (var index in part.triangles[sub])
                        bounds.Encapsulate(ingredient.transform.InverseTransformPoint(visual.transform.TransformPoint(points[index])));
                }
                visual.GetComponent<MeshFilter>().sharedMesh = baked;
                ingredient.OwnMesh(baked);
                visual.GetComponent<MeshRenderer>().sharedMaterials = part.skin.sharedMaterials;
                part.skin.sharedMesh = part.remaining;
            }
            var box = ingredient.GetComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }

        public void RestoreArm()
        {
            foreach (var part in surfaces) part.skin.sharedMesh = part.intact;
        }

        private void OnDestroy()
        {
            foreach (var part in surfaces) Destroy(part.remaining);
        }
    }
}
