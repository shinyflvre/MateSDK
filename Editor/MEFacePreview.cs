using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

internal sealed class MEFacePreview : IDisposable
{
    readonly PreviewRenderUtility preview;
    readonly GameObject clone;
    readonly GameObject source;
    readonly Dictionary<SkinnedMeshRenderer, SkinnedMeshRenderer> copies = new();
    readonly List<(SkinnedMeshRenderer renderer, int index, float weight)> changed = new();
    readonly Vector3 focus;
    readonly float radius;
    float yaw, pitch, offsetX, offsetY;
    float zoom = 1;

    internal MEFacePreview(GameObject model)
    {
        source = model;
        preview = new PreviewRenderUtility();
        try
        {
            clone = Object.Instantiate(model);
            clone.hideFlags = HideFlags.HideAndDontSave;
            clone.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            preview.AddSingleGO(clone);
            foreach (var behaviour in clone.GetComponentsInChildren<Behaviour>(true))
                if (behaviour && !(behaviour is Animator)) behaviour.enabled = false;
            clone.SetActive(true);
            var animator = clone.GetComponent<Animator>();
            if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.isHuman)
                throw new InvalidOperationException("The preview needs a valid Humanoid Animator on the model root.");
            animator.runtimeAnimatorController = null;
            animator.enabled = false;
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (!head) throw new InvalidOperationException("Map the Head bone in the Humanoid rig before opening the face preview.");
            var left = animator.GetBoneTransform(HumanBodyBones.LeftEye);
            var right = animator.GetBoneTransform(HumanBodyBones.RightEye);
            float height = Mathf.Max(.01f, Vector3.Distance(head.position, clone.transform.position));
            bool eyes = left && right && Vector3.Distance(left.position, right.position) > height * .013f;
            focus = eyes ? (left.position + right.position) / 2 : head.position + Vector3.up * height * .058f;
            radius = eyes ? Mathf.Clamp(Vector3.Distance(left.position, right.position) * 2.1f, height * .098f, height * .21f) : height * .124f;
            foreach (var renderer in clone.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                renderer.updateWhenOffscreen = true;
            var camera = preview.camera;
            camera.fieldOfView = 27;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.22f, .14f, .225f);
            camera.nearClipPlane = radius * .01f;
            camera.farClipPlane = radius * 100;
            preview.ambientColor = new Color(.43f, .41f, .45f);
            preview.lights[0].intensity = .85f;
            preview.lights[0].transform.rotation = Quaternion.Euler(22, 158, 0);
            preview.lights[1].intensity = .45f;
            preview.lights[1].transform.rotation = Quaternion.Euler(24, -45, 0);
        }
        catch { Dispose(); throw; }
    }

    internal void Pose(MEModelSetup setup, MEModel.Expression expression, float strength)
    {
        foreach (var item in changed)
            if (item.renderer) item.renderer.SetBlendShapeWeight(item.index, item.weight);
        changed.Clear();
        foreach (var binding in setup.bindings)
        {
            if (binding.expression != expression || !setup.ValidBinding(binding)) continue;
            if (!copies.TryGetValue(binding.renderer, out var renderer))
                copies[binding.renderer] = renderer = MEModelSetup.Resolve(source, clone, binding.renderer);
            int index = renderer.sharedMesh.GetBlendShapeIndex(binding.shape);
            float rest = renderer.GetBlendShapeWeight(index);
            changed.Add((renderer, index, rest));
            renderer.SetBlendShapeWeight(index, Mathf.Lerp(rest, binding.weight, strength));
        }
    }

    internal void Reset()
    {
        pitch = yaw = offsetY = offsetX = 0;
        zoom = 1;
    }

    internal void Draw(Rect rect, EditorWindow owner)
    {
        var e = Event.current;
        if (rect.Contains(e.mousePosition))
        {
            if (e.type == EventType.ScrollWheel)
            {
                zoom = Mathf.Clamp(zoom * Mathf.Exp(e.delta.y * .075f), .38f, 4f);
                e.Use();
                owner.Repaint();
            }
            else if (e.type == EventType.MouseDrag)
            {
                if (e.button == 0 && !e.shift)
                {
                    yaw -= e.delta.x * .7f;
                    pitch = Mathf.Clamp(pitch + e.delta.y * .5f, -80, 80);
                }
                else
                {
                    offsetX -= e.delta.x * 2 / rect.height * zoom;
                    offsetY += e.delta.y * 2 / rect.height * zoom;
                }
                e.Use();
                owner.Repaint();
            }
        }
        if (e.type != EventType.Repaint || rect.width < 2 || rect.height < 2) return;
        var camera = preview.camera;
        var rotation = Quaternion.Euler(pitch, yaw + 180, 0);
        float distance = radius * zoom / Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
        camera.transform.SetPositionAndRotation(focus + rotation * new Vector3(offsetX * radius, offsetY * radius, -distance), rotation);
        preview.BeginPreview(rect, GUIStyle.none);
        try { preview.Render(true); }
        finally { GUI.DrawTexture(rect, preview.EndPreview(), ScaleMode.StretchToFill); }
    }

    public void Dispose()
    {
        preview?.Cleanup();
        if (clone) Object.DestroyImmediate(clone);
    }
}
