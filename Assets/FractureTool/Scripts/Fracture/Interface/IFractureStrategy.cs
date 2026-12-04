using UnityEngine;

namespace FractureTool
{
    public interface IFractureStrategy
    {
        void Fracture(GameObject target);
        bool TryFracture(GameObject target);
    }
}
