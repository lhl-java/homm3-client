using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Homm3.Platform
{
    /// <summary>
    /// Ensures console & PC gamepad navigation never loses UI focus (Switch / PS5 / Xbox / Steam Deck).
    /// </summary>
    public sealed class ConsoleGamepadNavigator : MonoBehaviour
    {
        [SerializeField] private Selectable defaultFocusTarget;
        private GameObject _lastValidSelected;

        public void SetDefaultFocus(Selectable target)
        {
            defaultFocusTarget = target;
            FocusNow();
        }

        public void FocusNow()
        {
            var es = EventSystem.current;
            if (es == null || defaultFocusTarget == null) return;
            es.SetSelectedGameObject(defaultFocusTarget.gameObject);
            _lastValidSelected = defaultFocusTarget.gameObject;
        }

        private void LateUpdate()
        {
            var es = EventSystem.current;
            if (es == null) return;
            var cur = es.currentSelectedGameObject;
            if (cur != null && cur.activeInHierarchy)
            {
                _lastValidSelected = cur;
                return;
            }
            if (_lastValidSelected != null && _lastValidSelected.activeInHierarchy)
            {
                es.SetSelectedGameObject(_lastValidSelected);
            }
            else if (defaultFocusTarget != null && defaultFocusTarget.gameObject.activeInHierarchy)
            {
                es.SetSelectedGameObject(defaultFocusTarget.gameObject);
            }
        }
    }
}
