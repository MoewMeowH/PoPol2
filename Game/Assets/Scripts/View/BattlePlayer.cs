using System;
using ChessRogue.Rules.Battle;
using UnityEngine;

namespace ChessRogue.View
{
    /// <summary>계산이 끝난 전투의 사건을 차례로 재생한다.</summary>
    public sealed class BattlePlayer : MonoBehaviour
    {
        [SerializeField] private BoardView board;
        [SerializeField] private BattleHud hud;
        [SerializeField] private BoardMarks marks;

        private BattleResult _battle;
        private BoardState _state;
        private BattleEvent _current;
        private int _next;
        private float _elapsed;
        private int _speed = 1;

        public BoardState State => _state;
        public bool IsPlaying { get; private set; }

        /// <summary>새 전투를 틀었다.</summary>
        public event Action Started;

        private void OnEnable()
        {
            hud.SpeedChosen += SetSpeed;
            hud.SkipClicked += Skip;
            hud.ReplayClicked += Replay;
        }

        private void OnDisable()
        {
            hud.SpeedChosen -= SetSpeed;
            hud.SkipClicked -= Skip;
            hud.ReplayClicked -= Replay;
        }

        private void Start()
        {
            SetSpeed(_speed);
        }

        public void Play(BattleResult battle)
        {
            _battle = battle;
            board.Build(battle.Setup);
            Started?.Invoke();
            Replay();
        }

        /// <summary>재생을 그만두고 차례 표시를 지운다.</summary>
        public void Stop()
        {
            IsPlaying = false;
            marks.ShowTurn(null, _state);
        }

        /// <summary>UI가 새로 만들어졌을 때 지금 모습으로 다시 채운다.</summary>
        public void Redraw()
        {
            hud.Refresh(_state, _current);
        }

        public void Replay()
        {
            _state = new BoardState(_battle.Setup);
            _current = null;
            _next = 0;
            _elapsed = 0f;
            IsPlaying = true;
            Sync();
        }

        /// <summary>남은 사건을 연출 없이 모두 적용한다.</summary>
        public void Skip()
        {
            while (_next < _battle.Events.Count)
                _state.Apply(_battle.Events[_next++]);
            Finish();
        }

        public void SetSpeed(int speed)
        {
            _speed = speed;
            hud.ShowSpeed(speed);
        }

        private void Update()
        {
            if (!IsPlaying)
                return;

            _elapsed += Time.deltaTime * _speed;
            // 한 프레임보다 짧은 사건이 이어져도 배속이 느려지지 않게 남은 시간을 다음 사건으로 넘긴다.
            while (_elapsed >= Duration(_current))
            {
                _elapsed -= Duration(_current);
                if (_next == _battle.Events.Count)
                {
                    Finish();
                    return;
                }
                _current = _battle.Events[_next++];
                board.Sync(_state);
                _state.Apply(_current);
                marks.ShowTurn(_current, _state);
                hud.Refresh(_state, _current);
            }
            board.Show(_current, _state, _elapsed / Duration(_current));
        }

        private void Finish()
        {
            _current = null;
            IsPlaying = false;
            Sync();
        }

        private void Sync()
        {
            board.Sync(_state);
            marks.ShowTurn(_current, _state);
            hud.Refresh(_state, _current);
        }

        /// <summary>1배속에서 사건을 보여 주는 시간(초).</summary>
        private static float Duration(BattleEvent battleEvent) => battleEvent switch
        {
            null => 0f,
            RoundStarted _ => 0.5f,
            ShieldGranted _ => 0.15f,
            Moved _ => 0.45f,
            Captured _ => 0.8f,
            ShieldBroken _ => 0.6f,
            Promoted _ => 0.5f,
            Waited e => e.Reason == WaitReason.Held ? 0.12f : 0.4f,
            KingFell _ => 1f,
            AllOutStarted _ => 1f,
            BattleEnded _ => 0f,
            _ => throw new ArgumentException($"모르는 사건: {battleEvent}", nameof(battleEvent)),
        };
    }
}
