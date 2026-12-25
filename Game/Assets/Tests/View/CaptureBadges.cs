using System.Linq;
using UnityEngine;

namespace ChessRogue.View.Tests
{
    internal static class CaptureBadges
    {
        /// <summary>화면에 보이는 잡은 수 배지를 "칸 수"로 적은 것.</summary>
        public static string[] Shown() => Object.FindObjectsByType<UnitView>(FindObjectsSortMode.None)
            .Select(view => (view, badge: view.transform.Find("Standee/CaptureBadge")))
            .Where(pair => pair.badge.gameObject.activeSelf)
            .Select(pair => $"{BoardView.CellAt(pair.view.transform.localPosition)} {pair.badge.GetComponentInChildren<TextMesh>().text}")
            .ToArray();
    }
}
