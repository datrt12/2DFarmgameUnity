using UnityEngine;

namespace FarmDungeon
{
    public sealed class DungeonRock : MonoBehaviour,IDungeonDamageable
    {
        public Vector2Int Cell {get;private set;}
        DungeonManager manager;int health,lastAttack=-1;
        public void Configure(DungeonManager manager,Vector2Int cell,bool ore)
        {this.manager=manager;Cell=cell;health=ore?15:5;lastAttack=-1;}
        // A sword can break these brittle stones; descending never requires a missing pickaxe.
        public bool ReceiveHit(DamageHit hit)
        {
            if(health<=0||lastAttack==hit.attackID)return false;lastAttack=hit.attackID;health-=hit.amount;
            if(health<=0){manager.BreakRock(Cell,transform.position);gameObject.SetActive(false);}return true;
        }
    }
}
