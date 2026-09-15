// -----------------------------------------------------------------------------
//  EnvironmentBuilder.cs — the sun, the sky, the fog and the floodlights.
//  A day match, an evening match under lights or a night game are all produced
//  from the kick-off hour, so every career match can feel different.
// -----------------------------------------------------------------------------
using UnityEngine;
using FootballLife.Util;

namespace FootballLife.Stadium
{
    public static class EnvironmentBuilder
    {
        public static Light Build(Transform parent, float hour, out Cubemap sky)
        {
            // ---- sun ---------------------------------------------------------
            GameObject sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(parent, false);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;
            sun.shadowBias = 0.02f;

            float dayAmount = Mathf.Clamp01(Mathf.Sin((hour - 6f) / 12f * Mathf.PI));
            float intensity = Mathf.Lerp(0.08f, 1.15f, dayAmount);
            sun.intensity = intensity;
            sun.color = Color.Lerp(new Color(1f, 0.72f, 0.5f), new Color(1f, 0.97f, 0.92f), dayAmount);

            // sun position: rises in the east, sets in the west
            float sunElevation = Mathf.Lerp(-8f, 78f, dayAmount);
            float sunAzimuth = Mathf.Lerp(80f, 280f, Mathf.Clamp01((hour - 6f) / 12f));
            sunGo.transform.rotation = Quaternion.Euler(sunElevation, sunAzimuth, 0f);
            Vector3 sunDir = -sunGo.transform.forward;

            // ---- sky ----------------------------------------------------------
            sky = TexKit.Sky(128, sunDir, Mathf.Max(0.12f, dayAmount));
            Material skyMat = TexKit.SkyMaterial(sky);
            if (skyMat != null) RenderSettings.skybox = skyMat;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.07f, 0.09f, 0.16f), new Color(0.5f, 0.62f, 0.8f), dayAmount);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.05f, 0.06f, 0.1f), new Color(0.34f, 0.36f, 0.34f), dayAmount);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.03f, 0.03f, 0.05f), new Color(0.16f, 0.15f, 0.13f), dayAmount);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(new Color(0.05f, 0.06f, 0.11f), new Color(0.68f, 0.74f, 0.82f), dayAmount);
            RenderSettings.fogDensity = 0.0022f;

            return sun;
        }
    }
}
