using System.Collections.Generic;
using ChessRogue.Rules.Battle;
using UnityEngine;

namespace ChessRogue.View
{
    /// <summary>판과 말을 만들고, 사건 하나의 연출을 진행 정도에 따라 보여 준다.</summary>
    public sealed class BoardView : MonoBehaviour
    {
        [SerializeField] private Camera boardCamera;
        [SerializeField] private UnitView unitPrefab;
        [SerializeField] private Renderer tilePrefab;
        [SerializeField] private Material lightTile;
        [SerializeField] private Material darkTile;
        [SerializeField] private Material frame;
        [SerializeField] private Material playerMaterial;
        [SerializeField] private Material enemyMaterial;
        [SerializeField] private Color playerText = Color.blue;
        [SerializeField] private Color enemyText = Color.red;
        [SerializeField] private Shader textShader;
        [SerializeField] private float cameraPitch = 60f;
        [SerializeField, Tooltip("판의 긴 변 한 칸마다 카메라가 물러나는 거리")] private float cameraDistancePerCell = 2.4f;
        [SerializeField, Tooltip("판의 긴 변 한 칸마다 카메라가 보는 곳을 판 가운데에서 옮기는 거리. x는 순서 막대, z는 단추 자리")] private Vector3 cameraOffsetPerCell;

        private readonly List<UnitView> _units = new List<UnitView>();
        private Font _font;

        private void Awake()
        {
            _font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Segoe UI Symbol" }, 96);
            // 기본 글자 셰이더는 깊이를 보지 않아 뒷줄 글자가 앞 말을 뚫고 보인다.
            _font.material.shader = textShader;
        }

        private void OnDestroy()
        {
            Destroy(_font);
        }

        public void Build(BattleSetup setup)
        {
            foreach (Transform child in transform)
                Destroy(child.gameObject);
            _units.Clear();

            for (int x = 0; x < setup.Width; x++)
            {
                for (int y = 0; y < setup.Height; y++)
                {
                    Renderer tile = Instantiate(tilePrefab, transform);
                    tile.transform.localPosition = new Vector3(x, -0.05f, y);
                    tile.sharedMaterial = (x + y) % 2 == 0 ? darkTile : lightTile;
                }
            }

            var center = new Vector3((setup.Width - 1) * 0.5f, 0f, (setup.Height - 1) * 0.5f);
            Renderer board = Instantiate(tilePrefab, transform);
            board.transform.localPosition = center + Vector3.down * 0.3f;
            board.transform.localScale = new Vector3(setup.Width + 0.6f, 0.4f, setup.Height + 0.6f);
            board.sharedMaterial = frame;

            foreach (UnitSetup unit in setup.Units)
            {
                bool isPlayer = unit.Side == Side.Player;
                UnitView view = Instantiate(unitPrefab, transform);
                view.Init(isPlayer ? playerMaterial : enemyMaterial, isPlayer ? playerText : enemyText, _font);
                _units.Add(view);
            }

            Quaternion rotation = Quaternion.Euler(cameraPitch, 0f, 0f);
            int longSide = Mathf.Max(setup.Width, setup.Height);
            boardCamera.transform.SetPositionAndRotation(
                transform.TransformPoint(center + cameraOffsetPerCell * longSide)
                    - rotation * Vector3.forward * (cameraDistancePerCell * longSide), rotation);
        }

        public void Sync(BoardState state)
        {
            for (int i = 0; i < _units.Count; i++)
                _units[i].Sync(state.Units[i], Position(state.Units[i].Cell));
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
                case KingFell e:
                    // 매 프레임 불리므로 foreach로 열거자를 할당하지 않는다.
                    for (int i = 0; i < e.LostShields.Count; i++)
                        _units[e.LostShields[i]].ShowShield(1f - t);
                    for (int i = 0; i < e.Stunned.Count; i++)
                        _units[e.Stunned[i]].ShowStun(t);
                    break;
            }
        }

        private static Vector3 Position(Cell cell) => new Vector3(cell.X, 0f, cell.Y);
    }
}
