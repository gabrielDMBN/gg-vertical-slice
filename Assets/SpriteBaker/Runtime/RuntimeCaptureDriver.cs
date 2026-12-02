#if UNITY_EDITOR
using System;
using UnityEngine;

namespace SpriteBaker
{
    [DefaultExecutionOrder(-32000)]
    public sealed class RuntimeCaptureDriver : MonoBehaviour
    {
        public Action Prepare;
        void Update() => Prepare?.Invoke();
    }
}
#endif
