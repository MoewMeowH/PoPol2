using ChessRogue.Rules.Battle;
using UnityEngine;

namespace ChessRogue.View
{
    /// <summary>판 위의 말 하나. 연출은 진행 정도 t(0~1)만 받아 그 순간의 모습을 만든다.</summary>
    public sealed class UnitView : MonoBehaviour
    {
        [SerializeField] private Transform standee;
        [SerializeField] private Renderer[] sideColored;
        [SerializeField] private TextMesh symbol;
        [SerializeField] private TextMesh pieceName;
        [SerializeField] private Transform shield;
        [SerializeField] private Transform stunMark;

        private Quaternion _standeeRest;
        private Vector3 _shieldRest;
        private Vector3 _stunRest;
        private PieceKind _kind;

        public void Init(Material sideMaterial, Color textColor, Font font)
        {
            _standeeRest = standee.localRotation;
            _shieldRest = shield.localScale;
            _stunRest = stunMark.localScale;
            foreach (Renderer part in sideColored)
                part.sharedMaterial = sideMaterial;
            foreach (TextMesh text in GetComponentsInChildren<TextMesh>(true))
            {
                text.font = font;
                text.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            symbol.color = textColor;
            pieceName.color = textColor;
        }

        /// <summary>연출이 남긴 자세를 지우고 판 상태 그대로 세운다.</summary>
        public void Sync(BoardState.Unit unit, Vector3 position)
        {
            gameObject.SetActive(unit.Alive);
            transform.localPosition = position;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            standee.localRotation = _standeeRest;
            ShowKind(unit.Kind);
            ShowShield(unit.HasShield ? 1f : 0f);
            ShowStun(unit.Stunned ? 1f : 0f);
        }

        public void Hop(Vector3 from, Vector3 to, float height, float t)
        {
            Vector3 position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            position.y += Mathf.Sin(t * Mathf.PI) * height;
            transform.localPosition = position;
        }

        /// <summary>잡은 말과 겹치지 않게 옆으로 튕겨 넘어지며 사라진다.</summary>
        public void Fall(Vector3 position, float t)
        {
            Hop(position, position + new Vector3(0.8f, 0f, 0f), 0.5f, t);
            transform.localRotation = Quaternion.Euler(0f, 0f, -100f * t);
            transform.localScale = Vector3.one * Mathf.Lerp(1f, 0f, Mathf.InverseLerp(0.6f, 1f, t));
        }

        public void Shake(float t)
        {
            float angle = Mathf.Sin(t * Mathf.PI * 6f) * 14f * (1f - t);
            standee.localRotation = _standeeRest * Quaternion.Euler(0f, 0f, angle);
        }

        public void Promote(PieceKind kind, float t)
        {
            standee.localRotation = _standeeRest * Quaternion.Euler(0f, t * 360f, 0f);
            if (t >= 0.5f)
                ShowKind(kind);
        }

        public void ShowShield(float amount)
        {
            shield.gameObject.SetActive(amount > 0f);
            shield.localScale = _shieldRest * amount;
        }

        public void ShowStun(float amount)
        {
            stunMark.gameObject.SetActive(amount > 0f);
            stunMark.localScale = _stunRest * amount;
        }

        private void ShowKind(PieceKind kind)
        {
            if (_kind == kind && symbol.text.Length > 0)
                return;
            _kind = kind;
            symbol.text = PieceLabels.Symbol(kind);
            pieceName.text = PieceLabels.Name(kind);
        }
    }
}
