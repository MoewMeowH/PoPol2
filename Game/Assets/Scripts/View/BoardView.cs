using System.Collections.Generic;
using ChessRogue.Rules.Battle;
using UnityEngine;

namespace ChessRogue.View
{
    /// <summary>판 위에 말을 세우고, 사건 하나의 연출을 진행 정도에 따라 보여 준다.</summary>
    public sealed class BoardView : MonoBehaviour
    {
        [SerializeField] private Camera boardCamera;
        [SerializeField] private UnitView unitPrefab;
        [SerializeField] private Material playerMaterial;
        [SerializeField] private Material enemyMaterial;
        [SerializeField, Tooltip("보통 화면에서의 카메라 세로 화각")] private float fieldOfView = 30f;
        [SerializeField, Tooltip("화면이 이 비율(가로 ÷ 세로)보다 좁으면 판의 좌우가 잘리지 않게 화각을 넓힌다")] private float narrowAspect = 1.6f;
        [SerializeField, Tooltip("끌 때 말을 드는 높이")] private float dragHeight = 0.6f;

        private readonly List<UnitView> _units = new List<UnitView>();
        private BattleSetup _setup;

        private void LateUpdate()
        {
            float widen = Mathf.Max(1f, narrowAspect / boardCamera.aspect);
            boardCamera.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * widen);
        }

        public void Build(BattleSetup setup)
        {
            foreach (Transform child in transform)
                Destroy(child.gameObject);
            _units.Clear();
            _setup = setup;

            foreach (UnitSetup unit in setup.Units)
            {
                UnitView view = Instantiate(unitPrefab, transform);
                view.Init(unit.Side, unit.Side == Side.Player ? playerMaterial : enemyMaterial);
                _units.Add(view);
            }
        }

        public void Sync(BoardState state)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                _units[i].Sync(state.Units[i], Position(state.Units[i].Cell));
                _units[i].ShowStance(state.AllOut ? Stance.Assault : _setup.Units[i].Stance);
            }
        }

        /// <summary>전투 전 배치를 보인다. 시작하면 킹 보호막을 받을 말에도 방패를 미리 단다.</summary>
        public void ShowDeployment(BattleSetup setup, BattleBoard battleBoard)
        {
            _setup = setup;
            Sync(new BoardState(setup));
            for (int i = 0; i < _units.Count; i++)
            {
                if (battleBoard.GetsKingShield(battleBoard.Units[i]))
                    _units[i].ShowShield(1f);
            }
        }

        public void ShowCaptures(int unit, int count) => _units[unit].ShowCaptures(count);

        /// <summary>말 하나를 돋보이게 한다. 없으면 -1.</summary>
        public void Highlight(int unit)
        {
            for (int i = 0; i < _units.Count; i++)
                _units[i].Highlight(i == unit);
        }

        /// <summary>끌고 있는 말을 바닥의 이 자리에 든다.</summary>
        public void Drag(int unit, Vector3 ground)
        {
            _units[unit].transform.localPosition = ground + Vector3.up * dragHeight;
        }

        public Vector3 PositionOf(int unit) => _units[unit].transform.localPosition;

        /// <summary>화면 자리(왼쪽 아래 0 ~ 오른쪽 위 1)에서 판으로 쏘는 광선.</summary>
        public Ray RayAt(Vector2 viewport) => boardCamera.ViewportPointToRay(viewport);

        /// <summary>광선이 닿는 말. 보이는 그림을 먼저 보고, 없으면 바닥 칸의 말을 찾는다. 없으면 -1.</summary>
        public int UnitAt(Ray ray)
        {
            int nearest = -1;
            float nearestDistance = float.PositiveInfinity;
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].isActiveAndEnabled && _units[i].Hit(ray, out float distance) && distance < nearestDistance)
                {
                    nearest = i;
                    nearestDistance = distance;
                }
            }
            if (nearest >= 0)
                return nearest;

            Cell cell = CellAt(GroundAt(ray));
            // 매 프레임 불리므로 람다로 찾지 않는다.
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].isActiveAndEnabled && CellAt(_units[i].transform.localPosition) == cell)
                    return i;
            }
            return -1;
        }

        /// <summary>광선이 판 바닥과 만나는 자리. 카메라가 늘 판을 내려다보므로 반드시 만난다.</summary>
        public Vector3 GroundAt(Ray ray)
        {
            new Plane(transform.up, transform.position).Raycast(ray, out float distance);
            return transform.InverseTransformPoint(ray.GetPoint(distance));
        }

        /// <summary>사건의 연출 가운데 t(0~1) 순간을 보여 준다. state는 이 사건까지 적용된 판이다.</summary>
        public void Show(BattleEvent battleEvent, BoardState state, float t)
        {
            switch (battleEvent)
            {
                case ShieldGranted e:
                    _units[e.UnitId].ShowShield(t);
                    break;
                case Moved e:
                    _units[e.UnitId].Hop(Position(e.From), Position(e.To), 0.6f, t);
                    break;
                case Captured e:
                    _units[e.UnitId].Hop(Position(e.From), Position(e.To), 1f, Mathf.InverseLerp(0f, 0.55f, t));
                    if (t >= 0.55f)
                        _units[e.UnitId].ShowCaptures(state.Units[e.UnitId]);
                    _units[e.TargetId].Fall(Position(e.To), Mathf.InverseLerp(0.4f, 1f, t));
                    break;
                case ShieldBroken e:
                    Vector3 home = Position(state.Units[e.UnitId].Cell);
                    Vector3 target = Position(state.Units[e.TargetId].Cell);
                    // 닿기 직전까지 갔다가 제자리로 돌아온다.
                    Vector3 contact = Vector3.MoveTowards(target, home, 0.7f);
                    _units[e.UnitId].Hop(home, contact, 0f, 1f - Mathf.Abs(t * 2f - 1f));
                    _units[e.TargetId].Shake(Mathf.InverseLerp(0.45f, 1f, t));
                    _units[e.TargetId].ShowShield(1f - Mathf.InverseLerp(0.45f, 0.7f, t));
                    break;
                case Promoted e:
                    _units[e.UnitId].Promote(e.Kind, t);
                    break;
                case Waited e when e.Reason == WaitReason.Stunned:
                    _units[e.UnitId].Shake(t);
                    _units[e.UnitId].ShowStun(1f - t);
                    break;
                case AllOutStarted _:
                    for (int i = 0; i < _units.Count; i++)
                        _units[i].ShowStance(Stance.Assault);
                    break;
                case KingFell e:
                    // 매 프레임 불리므로 foreach로 열거자를 할당하지 않는다.
                    for (int i = 0; i < e.LostShields.Count; i++)
                        _units[e.LostShields[i]].ShowShield(1f - t);
                    for (int i = 0; i < e.Stunned.Count; i++)
                        _units[e.Stunned[i]].ShowStun(t);
                    break;
            }
        }

        public static Vector3 Position(Cell cell) => new Vector3(cell.X, 0f, cell.Y);

        public static Cell CellAt(Vector3 position) => new Cell(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z));
    }
}
