using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>Zone sensible invisible posée sur une carte déjà dessinée (monde, personnage) : survol et clic à la souris.</summary>
    public class UIHotspot : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
    {
        public event Action Hovered, Clicked;

        public static UIHotspot On(Component target)
        {
            var zone = UIFactory.Stretch(target.transform, "Zone_Souris");
            zone.SetAsLastSibling();
            var img = zone.gameObject.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = true;
            return zone.gameObject.AddComponent<UIHotspot>();
        }

        public void OnPointerEnter(PointerEventData e) => Hovered?.Invoke();
        public void OnPointerClick(PointerEventData e) => Clicked?.Invoke();
    }
}
