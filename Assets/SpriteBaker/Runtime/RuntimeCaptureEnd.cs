#if UNITY_EDITOR
using System;
using UnityEngine;

namespace SpriteBaker
{
    [DefaultExecutionOrder(32000)]
    public sealed class RuntimeCaptureEnd : MonoBehaviour
    {
        public Action Tick;
        void LateUpdate() => Tick?.Invoke();
    }
}
#endif
