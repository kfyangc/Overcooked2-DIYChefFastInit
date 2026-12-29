using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace OC2DIYChef
{
    // Identifies render-only instances to optional integrations, without naming real player chefs.
    public sealed class ChefGridPortraitActor : MonoBehaviour { }

    // Internal seam shared by the static and animated renderers. This module owns
    // the native chef setup, its pending load, camera, lighting and GPU targets;
    // callers only supply pose/framing and decide when to render.
    internal sealed class ChefGridPreviewScene : IDisposable
    {
        static readonly FieldInfo cachedAnimator = AccessTools.Field(typeof(FrontendChef), "m_ChefAnimator");
        static readonly int choosingChef = Animator.StringToHash("TrigChooseChef");
        // Native frontend P1 yaw 158.3638°, viewed by its zero-yaw camera.
        // Our portrait camera faces 180°, so retain the same relative turn.
        internal const float FixedYaw = -21.6362f;
        internal readonly GameObject Stage, Actor;
        internal readonly FrontendChef View;
        internal readonly ChefMeshReplacer Replacer;
        internal readonly Camera Camera;
        readonly List<RenderTexture> targets = new List<RenderTexture>();
        readonly Light keyLight;
        readonly List<KeyValuePair<Light, int>> savedMasks = new List<KeyValuePair<Light, int>>();
        bool disposed;

        internal ChefGridPreviewScene(FrontendChefCustomisation source, Vector3 position, Color background)
        {
            Stage = new GameObject("DIYChef preview scene");
            Stage.transform.position = position;
            try
            {
                var original = (ChefMeshReplacer)AccessTools.Field(typeof(FrontendChefCustomisation), "m_chef").GetValue(source);
                var template = AccessTools.Field(typeof(ChefMeshReplacer), "m_chefTemplatePrefab");
                Actor = new GameObject("Preview chef");
                Actor.transform.SetParent(Stage.transform, false);
                Actor.transform.localRotation = Quaternion.Euler(0, FixedYaw, 0);
                Actor.AddComponent<ChefGridPortraitActor>();
                var placeholder = new GameObject("Chef");
                placeholder.transform.SetParent(Actor.transform, false);
                Replacer = Actor.AddComponent<ChefMeshReplacer>();
                template.SetValue(Replacer, template.GetValue(original));
                AccessTools.Field(typeof(ChefMeshReplacer), "m_modelType").SetValue(Replacer, ChefMeshReplacer.ChefModelType.FrontEnd);
                var originalHat = source.GetComponent<HatMeshVisibility>() ?? original.GetComponent<HatMeshVisibility>();
                if (originalHat != null)
                {
                    var hats = Actor.AddComponent<HatMeshVisibility>();
                    hats.m_meshes = originalHat.m_meshes;
                    hats.m_stateFlags = originalHat.m_stateFlags;
                }
                View = Actor.AddComponent<FrontendChef>();
                var originalView = source.GetComponent<FrontendChef>() ?? original.GetComponent<FrontendChef>();
                if (originalView != null)
                    foreach (string name in new[] { "m_StandardSkinShader", "m_StandardClothesShader", "m_UISkinShader", "m_UIClothesShader" })
                    {
                        var field = AccessTools.Field(typeof(FrontendChef), name);
                        field.SetValue(View, field.GetValue(originalView));
                    }
                View.SetShaderMode(FrontendChef.ShaderMode.eUI);
                View.SetUIChefAmbientLighting(new Color(0.8f, 0.8f, 0.8f, 1));
                var cameraObject = new GameObject("Preview camera");
                cameraObject.transform.SetParent(Stage.transform, false);
                Camera = cameraObject.AddComponent<Camera>();
                Camera.enabled = false;
                Camera.orthographic = true;
                Camera.clearFlags = CameraClearFlags.SolidColor;
                Camera.backgroundColor = background;
                Camera.useOcclusionCulling = false;
                Camera.nearClipPlane = 0.01f;
                Camera.farClipPlane = 30;
                Camera.cullingMask = (1 << Actor.layer) | (1 << HatData.hatLayer);
                var lamp = new GameObject("Preview light");
                lamp.transform.SetParent(Stage.transform, false);
                lamp.transform.localPosition = new Vector3(-2, 3, 4);
                var light = lamp.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 12;
                light.intensity = 1.35f;
                light.shadows = LightShadows.None;
                var key = new GameObject("Preview key light");
                key.transform.SetParent(Stage.transform, false);
                key.transform.localRotation = Quaternion.Euler(35, 150, 0);
                keyLight = key.AddComponent<Light>();
                keyLight.enabled = false;
                keyLight.type = LightType.Directional;
                keyLight.color = Color.white;
                // Leave headroom for highlights on white hats and fur where both lamps overlap.
                keyLight.intensity = 0.4f;
                keyLight.shadows = LightShadows.None;
                keyLight.cullingMask = Camera.cullingMask;
            }
            catch { Dispose(); throw; }
        }

        // Distance isolates local lamps, but DLC menu suns reach the entire stage.
        // Query both layers for each draw so background changes and hat-only lights
        // are handled without scanning every object or retaining scene references.
        void ExcludeDirectionalLights(int layer)
        {
            foreach (var light in Light.GetLights(LightType.Directional, layer))
            {
                if (light == null || light == keyLight) continue;
                int mask = light.cullingMask;
                if ((mask & Camera.cullingMask) == 0) continue;
                savedMasks.Add(new KeyValuePair<Light, int>(light, mask));
                light.cullingMask = mask & ~Camera.cullingMask;
            }
        }

        internal void Render()
        {
            // StartScreenFlow changes global lighting when returning from a DLC.
            // Capture it per draw, since the active background can change between frames.
            var mode = RenderSettings.ambientMode;
            var sky = RenderSettings.ambientSkyColor;
            var equator = RenderSettings.ambientEquatorColor;
            var ground = RenderSettings.ambientGroundColor;
            float reflection = RenderSettings.reflectionIntensity;
            bool fog = RenderSettings.fog;
            try
            {
                var neutral = new Color(0.45f, 0.45f, 0.45f, 1);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientSkyColor = neutral;
                RenderSettings.ambientEquatorColor = neutral;
                RenderSettings.ambientGroundColor = neutral;
                RenderSettings.reflectionIntensity = 0;
                RenderSettings.fog = false;
                ExcludeDirectionalLights(Actor.layer);
                ExcludeDirectionalLights(HatData.hatLayer);
                keyLight.enabled = true;
                Camera.Render();
            }
            finally
            {
                RenderSettings.fog = fog;
                RenderSettings.reflectionIntensity = reflection;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = equator;
                RenderSettings.ambientGroundColor = ground;
                RenderSettings.ambientMode = mode;
                if (keyLight != null) keyLight.enabled = false;
                foreach (var pair in savedMasks)
                    if (pair.Key != null) pair.Key.cullingMask = pair.Value;
                savedMasks.Clear();
            }
        }

        internal RenderTexture CreateTarget(int size, RenderTextureFormat format)
        {
            if (disposed) throw new ObjectDisposedException("ChefGridPreviewScene");
            var target = new RenderTexture(size, size, 24, format);
            targets.Add(target); // Own it even if GPU allocation fails.
            target.Create();
            return target;
        }

        internal void PlaySelectingAnimation(int slot)
        {
            // Native SetChefData caches this animator before discovering the
            // AnimationSet parameter, but only discovers it when customisation
            // is present. Our render-only actor intentionally has no such menu.
            // Let SetCorrectAnimations acquire it again and perform its own check.
            cachedAnimator.SetValue(View, null);
            View.SetAnimationSet((FrontendChef.AnimationSet)slot);
            // Same trigger as FrontendChefCustomisation.PlaySelectingAnimation.
            // AnimationSet alone enters the van's normal idle, not its selector pose.
            var animator = cachedAnimator.GetValue(View) as Animator;
            if (animator != null && animator.HasParameter(choosingChef)) animator.SetTrigger(choosingChef);
        }

        internal void SilenceModel()
        {
            var model = View.ChefModel;
            foreach (var audio in model.GetComponentsInChildren<AudioSource>(true)) audio.enabled = false;
            foreach (var audio in model.GetComponentsInChildren<AnimatorAudioComponent>(true)) audio.enabled = false;
            foreach (var rumble in model.GetComponentsInChildren<AnimatorRumbleComponent>(true)) rumble.enabled = false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (Replacer != null) ChefLoading.Cancel(Replacer);
            if (Camera != null) Camera.targetTexture = null;
            foreach (var target in targets)
                if (target != null) { target.Release(); Object.Destroy(target); }
            targets.Clear();
            if (Stage != null) { Stage.SetActive(false); Object.Destroy(Stage); }
        }
    }
}
