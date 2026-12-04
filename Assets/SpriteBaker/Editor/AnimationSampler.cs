using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace SpriteBaker
{
    internal sealed class AnimationSampler : IDisposable
    {
        readonly GameObject root;
        readonly Transform model;
        readonly bool runtime, lockRoot;
        readonly Vector3 localPosition, localScale;
        readonly Quaternion localRotation;
        Animator animator;
        Animation legacy;
        PlayableGraph graph;
        AnimationClipPlayable playable;
        AnimatorCullingMode culling;
        bool ownsAnimationMode, rootMotion, legacyPlaying;
        float legacySpeed;
        AnimationState legacyState;
        readonly AnimationModeDriver driver;

        internal AnimationSampler(CaptureEnvironment env, bool runtime, bool lockRoot)
        {
            root = env.AnimationRoot;
            model = env.Model.transform;
            this.runtime = runtime;
            this.lockRoot = lockRoot;
            localPosition = model.localPosition;
            localRotation = model.localRotation;
            localScale = model.localScale;
            if (!runtime) driver = ScriptableObject.CreateInstance<AnimationModeDriver>();
        }

        internal string Validate(AnimationClip clip)
        {
            if (!clip) return null;
            var animatorOnRoot = root.GetComponent<Animator>();
            if (clip.humanMotion && (!animatorOnRoot || !animatorOnRoot.avatar ||
                                      !animatorOnRoot.avatar.isValid || !animatorOnRoot.avatar.isHuman))
                throw new InvalidOperationException($"{clip.name} requer um Animator com Avatar Humanoid válido na raiz escolhida.");
            if (clip.humanMotion) return null;

            var bindings = AnimationUtility.GetCurveBindings(clip).Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip)).ToArray();
            if (bindings.Length == 0) return null;
            var targets = bindings.GroupBy(b => (b.path, b.type)).Select(g => g.First()).ToArray();
            var missing = targets.Where(b => !AnimationUtility.GetAnimatedObject(root, b)).ToArray();
            var clipPath = AssetDatabase.GetAssetPath(clip);
            var importedOnRoot = !string.IsNullOrEmpty(clipPath) && animatorOnRoot && animatorOnRoot.avatar &&
                AssetDatabase.GetAssetPath(animatorOnRoot.avatar) == clipPath;
            foreach (var binding in bindings.Where(b => b.type == typeof(SkinnedMeshRenderer) &&
                         b.propertyName.StartsWith("blendShape.", StringComparison.Ordinal)))
                if (AnimationUtility.GetAnimatedObject(root, binding) is SkinnedMeshRenderer skin && skin.sharedMesh &&
                    skin.sharedMesh.GetBlendShapeIndex(binding.propertyName.Substring("blendShape.".Length)) < 0)
                    throw new InvalidOperationException($"{clip.name} requer o blend shape {binding.propertyName} em {binding.path}.");
            if (missing.Length == 0 || importedOnRoot) return null;
            var example = $"{missing[0].path}/{missing[0].propertyName}";
            if (missing.Length * 2 >= targets.Length)
                throw new InvalidOperationException($"{clip.name} tem {missing.Length}/{targets.Length} alvos incompatíveis com {root.name}. Exemplo: {example}. Confira a raiz e a hierarquia do rig.");
            return $"{clip.name} tem {missing.Length}/{targets.Length} alvos ausentes em {root.name}. Exemplo: {example}. Esses canais não serão amostrados.";
        }

        internal void Begin(AnimationClip clip, bool gameTime = false, float initialTime = 0)
        {
            End();
            Validate(clip);
            if (!clip) return;
            if (!runtime)
            {
                if (AnimationMode.InAnimationMode())
                    throw new InvalidOperationException("Feche o preview da janela Animation antes de iniciar o Sprite Baker.");
                AnimationMode.StartAnimationMode(driver);
                ownsAnimationMode = true;
                if (!clip.legacy && root.TryGetComponent(out Animator editAnimator) && editAnimator.isActiveAndEnabled)
                {
                    animator = editAnimator;
                    CreateGraph(clip, false);
                    graph.Play();
                }
                return;
            }
            if (clip.legacy || !root.TryGetComponent(out animator))
            {
                if (!clip.legacy && gameTime)
                    throw new InvalidOperationException("A reprodução real de clip não Legacy requer um Animator na raiz.");
                if (gameTime)
                {
                    legacy = root.GetComponent<Animation>();
                    if (!legacy || !(legacyState = legacy.Cast<AnimationState>().FirstOrDefault(s => s.clip == clip)))
                        throw new InvalidOperationException("Para reproduzir um clip Legacy, adicione-o ao componente Animation da raiz.");
                    legacyPlaying = legacy.IsPlaying(legacyState.name);
                    legacySpeed = legacyState.speed;
                    legacy.Play(legacyState.name);
                    legacyState.time = initialTime;
                }
                return;
            }

            CreateGraph(clip, gameTime);
            playable.SetTime(initialTime);
            graph.Play();
            graph.Evaluate(0);
        }

        void CreateGraph(AnimationClip clip, bool gameTime)
        {
            culling = animator.cullingMode;
            rootMotion = animator.applyRootMotion;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (lockRoot && rootMotion) animator.applyRootMotion = false;
            graph = PlayableGraph.Create("Sprite Baker " + clip.name);
            graph.SetTimeUpdateMode(gameTime ? DirectorUpdateMode.GameTime : DirectorUpdateMode.Manual);
            playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            var output = AnimationPlayableOutput.Create(graph, "Pose", animator);
            output.SetSourcePlayable(playable);
        }

        internal double PlaybackTime => playable.IsValid() ? playable.GetTime() : legacyState?.time ?? 0;
        internal void PausePlayback(bool paused)
        {
            if (playable.IsValid()) playable.SetSpeed(paused ? 0 : 1);
            if (legacyState != null) legacyState.speed = paused ? 0 : legacySpeed;
        }

        internal void Sample(AnimationClip clip, float time)
        {
            if (!clip) return;
            if (!runtime)
            {
                AnimationMode.BeginSampling();
                try
                {
                    if (graph.IsValid())
                        AnimationMode.SamplePlayableGraph(graph, 0, time);
                    else
                        AnimationMode.SampleAnimationClip(root, clip, time);
                }
                finally { AnimationMode.EndSampling(); }
            }
            else if (graph.IsValid())
            {
                playable.SetTime(time);
                graph.Evaluate(0);
            }
            else clip.SampleAnimation(root, time);
            StabilizeRoot();
        }

        internal void StabilizeRoot()
        {
            if (!lockRoot || !model) return;
            model.SetLocalPositionAndRotation(localPosition, localRotation);
            model.localScale = localScale;
        }

        internal void End()
        {
            if (ownsAnimationMode)
            {
                if (AnimationMode.InAnimationMode(driver)) AnimationMode.StopAnimationMode(driver);
                ownsAnimationMode = false;
            }
            if (graph.IsValid()) graph.Destroy();
            if (animator)
            {
                animator.cullingMode = culling;
                if (animator.applyRootMotion != rootMotion) animator.applyRootMotion = rootMotion;
                animator = null;
            }
            if (legacy && legacyState != null)
            {
                legacyState.speed = legacySpeed;
                if (!legacyPlaying) legacy.Stop(legacyState.name);
            }
            legacyState = null;
            legacy = null;
        }

        public void Dispose()
        {
            End();
            if (driver) UnityEngine.Object.DestroyImmediate(driver);
        }
    }
}
