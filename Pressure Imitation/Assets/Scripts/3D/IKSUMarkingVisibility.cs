using UnityEngine;

namespace ThreeD
{
    public class IKSUMarkingVisibility : MonoBehaviour
    {
        [SerializeField] private IKSU_260 _instrument;
        private Renderer[] _labels;
        private void Awake() { _labels = GetComponentsInChildren<Renderer>(); }
        private void LateUpdate()
        {
            bool visible = _instrument == null || !_instrument.IsActive;
            foreach (var label in _labels)
                if (label.enabled != visible) label.enabled = visible;
        }
    }
}
