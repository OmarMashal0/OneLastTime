using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Level5Hideout.Enemies
{
    public interface IEnemyMoveable
    {
        Rigidbody2D RB {get; set;}
        bool IsFacingRight{get; set;}

        void MoveEnemy(Vector2 velocity);
        void CheckForLeftOrRightFacing(Vector2 velocity);
    }
}
