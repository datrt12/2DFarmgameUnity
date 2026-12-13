// ============================================================================
// [CHỨC NĂNG]: DungeonEnemy — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
using UnityEngine;

namespace FarmDungeon
{
    public enum EnemyState { Idle,Patrol,Detect,Chase,Attack,Hit,Death }
    [RequireComponent(typeof(SpriteRenderer),typeof(CircleCollider2D),typeof(Rigidbody2D))]
    public sealed class DungeonEnemy : MonoBehaviour,IDungeonDamageable
    {
        public EnemyState State {get;private set;}
        public int Health {get;private set;}
        public int MaxHealth {get;private set;}
        public int Damage {get;private set;}
        public bool Elite {get;private set;}
        public int SpawnID {get;private set;}
        public EnemyDefinition Definition {get;private set;}
        DungeonManager manager;DungeonPlayer player;SpriteRenderer render;CircleCollider2D hurtbox;Rigidbody2D body;
        float speed,detection,cooldown,until,nextAttack,nextPath,nextPatrol,animationClock,hitUntil;
        Vector2 velocity,attackTarget,home;Vector2 facing=Vector2.down;Vector2Int waypoint;
        Color baseColor;bool delivered;int lastAttack=-1;
        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        void Awake()
        {
            render=GetComponent<SpriteRenderer>();hurtbox=GetComponent<CircleCollider2D>();body=GetComponent<Rigidbody2D>();
            body.bodyType=RigidbodyType2D.Kinematic;body.gravityScale=0;body.freezeRotation=true;hurtbox.isTrigger=true;hurtbox.radius=.34f;
            render.sortingLayerName="NguoiChoi";
        }
        public void Spawn(DungeonManager manager,int id,EnemyDefinition definition,FloorBalance balance,bool elite,Vector3 position)
        {
            this.manager=manager;player=DungeonPlayer.Instance;Definition=definition;SpawnID=id;Elite=elite;
            MaxHealth=Mathf.RoundToInt(balance.health*definition.healthScale*(elite?1.65f:1));Health=MaxHealth;
            Damage=Mathf.Max(1,Mathf.RoundToInt(balance.damage*definition.damageScale*(elite?1.25f:1)));
            speed=balance.speed*definition.speedScale*(elite?1.1f:1);detection=balance.detection;cooldown=balance.attackCooldown;
            gameObject.SetActive(true);transform.position=position;body.position=position;home=position;
            transform.localScale=Vector3.one*(elite?1.12f:1);
            baseColor=elite?new Color(1,.72f,.35f):definition.kind==EnemyKind.Slime?new Color(.55f,.92f,.58f):Color.white;
            render.color=baseColor;render.enabled=true;render.flipX=false;hurtbox.enabled=true;State=EnemyState.Idle;until=Time.time+.25f;nextAttack=Time.time+.8f;nextPath=0;nextPatrol=Time.time+.6f;
            hitUntil=0;lastAttack=-1;animationClock=0;velocity=Vector2.zero;delivered=false;
            render.sprite=definition.frames[0];
        }
        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        void Update()
        {
            if(manager==null||player==null||manager.Data==null)return;
            animationClock+=Time.deltaTime;
            if(State==EnemyState.Death)
            {
                float t=Mathf.Clamp01(1-(until-Time.time)/.45f);
                render.color=new Color(baseColor.r,baseColor.g,baseColor.b,1-t);
                transform.localScale=Vector3.one*(1-t*.5f);
                if(Definition.deathFrames!=null&&Definition.deathFrames.Length>0)render.sprite=Definition.deathFrames[Mathf.Min(Definition.deathFrames.Length-1,(int)(t*Definition.deathFrames.Length))];
                if(Time.time>=until)gameObject.SetActive(false);return;
            }
            render.sortingOrder=Mathf.RoundToInt(-transform.position.y*100);
            Animate();
            if(DungeonPlayer.ControlBlocked)
            {
                velocity=Vector2.zero;float dt=Time.deltaTime;until+=dt;nextAttack+=dt;nextPath+=dt;nextPatrol+=dt;hitUntil+=dt;return;
            }
            if(State==EnemyState.Hit)
            {render.color=((int)(Time.time*30)%2==0)?new Color(1,.35f,.3f):baseColor;if(Time.time>=until){State=EnemyState.Chase;render.color=baseColor;}return;}
            float distance=Vector2.Distance(transform.position,player.transform.position);
            if(distance>detection+7){State=EnemyState.Idle;velocity=Vector2.zero;return;}
            switch(State)
            {
                case EnemyState.Idle:
                    velocity=Vector2.zero;
                    if(distance<=detection){State=EnemyState.Detect;until=Time.time+.22f;break;}
                    if(Time.time>=nextPatrol){State=EnemyState.Patrol;nextPatrol=0;}
                    break;
                case EnemyState.Patrol:
                    if(distance<=detection){State=EnemyState.Detect;until=Time.time+.22f;velocity=Vector2.zero;break;}
                    if(Time.time>=nextPatrol)
                    {
                        nextPatrol=Time.time+1.3f;var p=DungeonFloorData.Cell(transform.position);
                        var dir=DungeonGenerator.Directions[(SpawnID+(int)(Time.time*.7f))%4];
                        waypoint=manager.Data.Walkable(p+dir)?p+dir:p;State=EnemyState.Patrol;
                    }
                    MoveToward(DungeonFloorData.Center(waypoint),speed*.45f);break;
                case EnemyState.Detect:
                    if(Time.time>=until)State=EnemyState.Chase;break;
                case EnemyState.Chase:
                    if(distance>detection+3){State=EnemyState.Patrol;nextPatrol=0;break;}
                    float range=Definition.kind==EnemyKind.Skeleton?5f:Definition.kind==EnemyKind.Slime?2.4f:Definition.kind==EnemyKind.Insect||Definition.kind==EnemyKind.Shadow?3:1.4f;
                    if(distance<range&&Time.time>=nextAttack&&manager.ClearLine(transform.position,player.transform.position))
                    {State=EnemyState.Attack;until=Time.time+.42f;delivered=false;attackTarget=player.transform.position;velocity=Vector2.zero;break;}
                    if(Time.time>=nextPath)
                    {
                        nextPath=Time.time+.28f+(SpawnID%4)*.03f;
                        waypoint=manager.Navigation.Next(manager.Data,DungeonFloorData.Cell(transform.position),DungeonFloorData.Cell(player.transform.position));
                    }
                    Vector2 destination=DungeonFloorData.Center(waypoint);
                    if(Definition.kind==EnemyKind.Bat&&manager.ClearLine(transform.position,player.transform.position,true))destination=player.transform.position;
                    if(distance<.7f){velocity=Vector2.zero;break;}
                    MoveToward(destination,speed);break;
                case EnemyState.Attack:
                    // Clear orange wind-up, followed by a short committed strike that can be sidestepped.
                    render.color=Time.time<until?Color.Lerp(baseColor,new Color(1,.3f,.15f),.5f):baseColor;
                    if(Time.time<until){velocity=Vector2.zero;break;}
                    if(!delivered&&Definition.kind==EnemyKind.Skeleton)
                    {manager.Fire(transform.position,attackTarget-(Vector2)transform.position,Damage,Elite);delivered=true;}
                    if(Definition.kind!=EnemyKind.Skeleton)
                    {
                        MoveToward(attackTarget,Definition.kind==EnemyKind.Slime?7:speed*3);
                        if(!delivered&&Vector2.Distance(transform.position,player.transform.position)<.85f)
                        {
                            delivered=true;
                            if(player.Stats.TakeDamage(Damage)){player.GetComponent<PlayerMovement>().ApplyKnockback(((Vector2)player.transform.position-(Vector2)transform.position).normalized*3);CombatEffects.Show(player.transform.position,Damage,false);}
                        }
                    }
                    if(Time.time>=until+.26f){State=EnemyState.Chase;nextAttack=Time.time+cooldown;velocity=Vector2.zero;render.color=baseColor;}
                    break;
            }
        }
        void MoveToward(Vector2 p,float rate)
        {var delta=p-(Vector2)transform.position;velocity=delta.magnitude<.08f?Vector2.zero:delta.normalized*rate;if(velocity.sqrMagnitude>.01f)facing=velocity.normalized;}
        // [Cập nhật vật lý] Xử lý di chuyển và va chạm Rigidbody2D theo chu kỳ cố định
        void FixedUpdate()
        {
            if(manager==null||State==EnemyState.Death||DungeonPlayer.ControlBlocked)return;
            Vector2 p=body.position;Vector2 step=velocity*Time.fixedDeltaTime;
            bool flight=Definition!=null&&Definition.kind==EnemyKind.Bat;
            if(manager.CanOccupy(p+step,flight))body.MovePosition(p+step);
            else if(manager.CanOccupy(p+new Vector2(step.x,0),flight))body.MovePosition(p+new Vector2(step.x,0));
            else if(manager.CanOccupy(p+new Vector2(0,step.y),flight))body.MovePosition(p+new Vector2(0,step.y));
            else nextPath=0;
            if(State==EnemyState.Hit)velocity=Vector2.Lerp(velocity,Vector2.zero,.2f);
        }
        void Animate()
        {
            if(Definition.frames==null||Definition.frames.Length==0)return;
            int row=Mathf.Abs(facing.x)>Mathf.Abs(facing.y)?(facing.x>0?1:3):(facing.y>0?2:0);
            int count=Mathf.Max(1,Definition.framesPerDirection);
            if(Definition.singleDirection){row=0;render.flipX=facing.x<0;}
            float rate=State==EnemyState.Idle?3:State==EnemyState.Attack?13:9;
            int frame=(int)(animationClock*rate)%count+row*count;
            var sprite=Definition.frames[frame%Definition.frames.Length];
            if(sprite!=null)render.sprite=sprite;
        }
        public bool ReceiveHit(DamageHit hit)
        {
            if(Health<=0||hit.amount<=0||Time.time<hitUntil||lastAttack==hit.attackID)return false;
            lastAttack=hit.attackID;hitUntil=Time.time+.13f;Health=Mathf.Max(0,Health-hit.amount);
            if(Health==0)
            {
                State=EnemyState.Death;until=Time.time+.45f;hurtbox.enabled=false;velocity=Vector2.zero;manager.EnemyKilled(this);return true;
            }
            State=EnemyState.Hit;until=Time.time+.20f;velocity=hit.knockback;render.color=Color.white;return true;
        }
    }
}
