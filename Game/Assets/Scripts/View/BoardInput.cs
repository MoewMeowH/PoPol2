using System;
using ChessRogue.Rules.Battle;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessRogue.View
{
    /// <summary>
    /// 판 위의 마우스: 말에 올리기 · 누르기 · 끌어 놓기. 말이 없으면 번호는 -1이다.
    /// 화면을 덮은 UI 바탕 요소가 입력을 받으므로, 단추나 메뉴 위의 누름은 판에 오지 않는다.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BoardInput : MonoBehaviour
    {
        [SerializeField] private BoardView board;
        [SerializeField, Tooltip("이만큼 움직이면 누르기가 아니라 끌기로 본다 (1080줄 화면의 픽셀)")] private float dragThreshold = 10f;

        private VisualElement _surface;
        private Vector2? _pointer;
        private int _hovered = -1;
        private int _pressed = -1;
        private Vector2 _pressedAt;
        private Vector3 _grabOffset;
        private bool _isDragging;

        /// <summary>끌 수 있는 말인가. 끄는 중에 false가 되면 끌기를 그만둔다.</summary>
        public Func<int, bool> CanDrag { get; set; } = _ => false;

        public event Action<int> Hovered;
        public event Action<int, Vector2> Clicked;
        public event Action<int, Cell> Dragged;
        public event Action<int, Cell> Dropped;

        /// <summary>놓지 못하고 끌기가 끊겼다.</summary>
        public event Action DragCanceled;

        private void OnEnable()
        {
            _surface = GetComponent<UIDocument>().rootVisualElement.Q("board-input");
            _surface.RegisterCallback<PointerDownEvent>(OnDown);
            _surface.RegisterCallback<PointerMoveEvent>(OnMove);
            _surface.RegisterCallback<PointerUpEvent>(OnUp);
            _surface.RegisterCallback<PointerLeaveEvent>(OnLeave);
            _surface.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        private void OnDisable()
        {
            _surface.UnregisterCallback<PointerDownEvent>(OnDown);
            _surface.UnregisterCallback<PointerMoveEvent>(OnMove);
            _surface.UnregisterCallback<PointerUpEvent>(OnUp);
            _surface.UnregisterCallback<PointerLeaveEvent>(OnLeave);
            _surface.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            // 다시 켜지면 흐름이 화면을 처음부터 채우므로 여기서는 알리지 않는다.
            _pressed = -1;
            _isDragging = false;
            _pointer = null;
            _hovered = -1;
        }

        private void Update()
        {
            // 전투 중에는 마우스가 가만히 있어도 그 아래로 말이 지나간다.
            if (!_isDragging)
                Hover(_pointer.HasValue ? board.UnitAt(RayAt(_pointer.Value)) : -1);
        }

        private void OnDown(PointerDownEvent e)
        {
            if (e.button != 0)
                return;
            _pointer = e.position;
            Ray ray = RayAt(e.position);
            _pressed = board.UnitAt(ray);
            _pressedAt = e.position;
            if (_pressed >= 0)
                _grabOffset = board.PositionOf(_pressed) - board.GroundAt(ray);
            _surface.CapturePointer(e.pointerId);
        }

        private void OnMove(PointerMoveEvent e)
        {
            _pointer = e.position;
            if (!_surface.HasPointerCapture(e.pointerId) || _pressed < 0)
                return;
            if (_isDragging && !CanDrag(_pressed))
            {
                CancelPress();
                return;
            }
            if (!_isDragging)
            {
                if (((Vector2)e.position - _pressedAt).magnitude < dragThreshold || !CanDrag(_pressed))
                    return;
                _isDragging = true;
            }
            Vector3 foot = Foot(e.position);
            board.Drag(_pressed, foot);
            Dragged?.Invoke(_pressed, BoardView.CellAt(foot));
        }

        private void OnUp(PointerUpEvent e)
        {
            if (e.button != 0 || !_surface.HasPointerCapture(e.pointerId))
                return;
            int unit = _pressed;
            bool wasDragging = _isDragging;
            _pressed = -1;
            _isDragging = false;
            _surface.ReleasePointer(e.pointerId);

            if (wasDragging && CanDrag(unit))
                Dropped?.Invoke(unit, BoardView.CellAt(Foot(e.position)));
            else if (wasDragging)
                DragCanceled?.Invoke();
            else if (((Vector2)e.position - _pressedAt).magnitude < dragThreshold)
                Clicked?.Invoke(unit, e.position);
        }

        private void OnLeave(PointerLeaveEvent e)
        {
            _pointer = null;
        }

        private void OnCaptureOut(PointerCaptureOutEvent e)
        {
            CancelPress();
        }

        private void CancelPress()
        {
            _pressed = -1;
            if (!_isDragging)
                return;
            _isDragging = false;
            DragCanceled?.Invoke();
        }

        private void Hover(int unit)
        {
            if (_hovered == unit)
                return;
            _hovered = unit;
            Hovered?.Invoke(unit);
        }

        private Vector3 Foot(Vector2 position) => board.GroundAt(RayAt(position)) + _grabOffset;

        private Ray RayAt(Vector2 position)
        {
            Rect screen = _surface.panel.visualTree.worldBound;
            return board.RayAt(new Vector2(position.x / screen.width, 1f - position.y / screen.height));
        }
    }
}
