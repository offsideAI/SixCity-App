using UnityEngine;
using UnityEngine.Rendering;

namespace SixCity.Core
{
    /// <summary>Everything that differs in cost between devices. Chosen once at start-up.</summary>
    [CreateAssetMenu(menuName = "SixCity/Quality Tier")]
    public sealed class QualityTier : ScriptableObject
    {
        public RenderPipelineAsset pipeline;
        public int targetFps = 60;
        public int nearRadius = 2;
        public int farRadius = 8;
        public int walkers = 24;
        public float moduleDistance = 260f;
        public float treeDistance = 420f;
        public bool cinematicCamera = true; // bloom, vignette, motion blur and photo mode; off on Vision Pro
        public int raySteps = 40; // how far reflections are traced through the street

        public bool television;       // played from a sofa: no touch, larger text, a remote or controller
        public int maxHeight;         // lines sent to the screen at most; 0 for no limit

        public static QualityTier Active { get; private set; }

        public void Apply()
        {
            Active = this;
            QualitySettings.renderPipeline = pipeline;
            QualitySettings.vSyncCount = 0;
            Shader.SetGlobalFloat("_SixRaySteps", raySteps);
            Application.targetFrameRate = targetFps;
            Controls.Television = television;
            if (maxHeight > 0 && Screen.height > maxHeight) Screen.SetResolution(Mathf.RoundToInt((float)Screen.width / Screen.height * maxHeight), maxHeight, Screen.fullScreenMode);
        }
    }
}
