#if UNITY_EDITOR
using UnityEngine;

namespace SpriteBaker.Tests
{
    public sealed class RuntimeOutlineFixture : MonoBehaviour
    {
        public Material Outline;
        bool initialized;
        public bool LateRan { get; private set; }

        void Awake() => initialized = Application.isPlaying;

        void Start()
        {
            if (!initialized) return;
            var rim = GameObject.CreatePrimitive(PrimitiveType.Quad);
            rim.name = "Runtime outline mesh";
            rim.transform.SetParent(transform.Find("Body"), false);
            rim.transform.localPosition = new Vector3(0, 0, .025f);
            rim.transform.localScale = Vector3.one * 1.24f;
            rim.GetComponent<Renderer>().sharedMaterial = Outline;
        }

        void LateUpdate()
        {
            if (!initialized) return;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", Color.red);
            transform.Find("Body").GetComponent<Renderer>().SetPropertyBlock(block);
            LateRan = true;
        }
    }
}
#endif
