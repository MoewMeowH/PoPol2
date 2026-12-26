using System;
using ChessRogue.Rules.Battle;
using UnityEngine;

namespace ChessRogue.View
{
    /// <summary>말 종류마다 세울 그림.</summary>
    public sealed class StandeeSet : ScriptableObject
    {
        [Serializable]
        public sealed class Piece
        {
            public PieceKind kind;
            [Tooltip("한 칸을 1로 본 높이")] public float height;
            [Tooltip("오린 그림. 밑동 가운데가 원점이고 높이가 1이다")] public Mesh mesh;
            public Material player;
            public Material enemy;
            [Tooltip("받침 위 이동 무늬")] public Material moveSign;
        }

        [SerializeField] private Piece[] pieces;

        public Piece Get(PieceKind kind)
        {
            foreach (Piece piece in pieces)
            {
                if (piece.kind == kind)
                    return piece;
            }
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "그림이 없는 말");
        }
    }
}
