using ChessRogue.Rules.Battle;
using UnityEngine;

namespace ChessRogue.View
{
    /// <summary>판 위의 말 하나. 연출은 진행 정도 t(0~1)만 받아 그 순간의 모습을 만든다.</summary>
    public sealed class UnitView : MonoBehaviour
    {
        [SerializeField] private Transform standee;
        [SerializeField] private StandeeSet standees;
        [SerializeField, Tooltip("오린 그림. 재질은 앞면 · 판지 차례")] private MeshFilter art;
        [SerializeField] private Renderer foot;
        [SerializeField, Tooltip("받침 왼쪽 앞의 표")] private Renderer stanceSign;
        [SerializeField, Tooltip("받침 오른쪽 앞의 표")] private Renderer moveSign;
        [SerializeField, Tooltip("돌격 · 수비 · 호위 차례")] private Material[] stanceMaterials;
        [SerializeField, Tooltip("그림 오른쪽 위의 방패 배지")] private Transform shield;
        [SerializeField, Tooltip("돋보일 때 그림이 커지는 배수")] private float highlightScale = 1.12f;
        [SerializeField] private Transform stunMark;
        [SerializeField, Tooltip("그림 왼쪽 위의 잡은 수 배지")] private GameObject captureBadge;
        [SerializeField] private TextMesh captureCount;
        [SerializeField, Tooltip("배지 가운데가 그림 옆 끝에서 나가는 거리 · 위 끝에서 내려오는 거리 · 앞으로 나오는 거리")] private Vector3 badgeOffset = new Vector3(0.03f, 0.15f, 0.08f);
        [SerializeField, Tooltip("좁은 그림에서도 배지가 가운데에서 떨어지는 거리")] private float badgeMinX = 0.23f;

        private Quaternion _standeeRest;
        private Vector3 _shieldRest;
        private Vector3 _stunRest;
        private Side _side;
        private PieceKind? _kind;
        private int? _captures;

        public void Init(Side side, Material footMaterial)
        {
            _side = side;
            foot.sharedMaterial = footMaterial;
            _standeeRest = standee.localRotation;
            _shieldRest = shield.localScale;
            _stunRest = stunMark.localScale;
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
            ShowCaptures(unit);
        }

        public void ShowStance(Stance stance)
        {
            stanceSign.sharedMaterial = stanceMaterials[(int)stance];
        }

        public void Highlight(bool on)
        {
            standee.localScale = Vector3.one * (on ? highlightScale : 1f);
        }

        /// <summary>광선이 그림에 닿는가. distance는 광선이 시작한 곳에서의 거리.</summary>
        public bool Hit(Ray ray, out float distance)
        {
            Transform shape = art.transform;
            var local = new Ray(shape.InverseTransformPoint(ray.origin), shape.InverseTransformVector(ray.direction));
            bool hit = art.sharedMesh.bounds.IntersectRay(local, out float localDistance);
            distance = Vector3.Distance(ray.origin, shape.TransformPoint(local.GetPoint(localDistance)));
            return hit;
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

        /// <summary>누구 때문에 졌는지 보이려는 수라 적 말에만 단다.</summary>
        public void ShowCaptures(BoardState.Unit unit) => ShowCaptures(unit.Side == Side.Enemy ? unit.Captures : 0);

        public void ShowCaptures(int count)
        {
            if (_captures == count)
                return;
            _captures = count;
            captureBadge.SetActive(count > 0);
            captureCount.text = count.ToString();
        }

        private void ShowKind(PieceKind kind)
        {
            if (_kind == kind)
                return;
            _kind = kind;
            StandeeSet.Piece piece = standees.Get(kind);
            art.sharedMesh = piece.mesh;
            art.transform.localScale = Vector3.one * piece.height;
            var artRenderer = art.GetComponent<MeshRenderer>();
            Material[] materials = artRenderer.sharedMaterials;
            materials[0] = _side == Side.Player ? piece.player : piece.enemy;
            artRenderer.sharedMaterials = materials;
            moveSign.sharedMaterial = piece.moveSign;

            Bounds bounds = piece.mesh.bounds;
            float y = piece.height - badgeOffset.y;
            shield.localPosition = new Vector3(Mathf.Max(bounds.max.x * piece.height + badgeOffset.x, badgeMinX), y, -badgeOffset.z);
            captureBadge.transform.localPosition = new Vector3(Mathf.Min(bounds.min.x * piece.height - badgeOffset.x, -badgeMinX), y, -badgeOffset.z);
        }
    }
}
