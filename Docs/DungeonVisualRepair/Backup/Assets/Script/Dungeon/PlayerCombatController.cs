using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace FarmDungeon
{
    public readonly struct DamageHit
    {
        public readonly int amount,attackID;public readonly bool critical;public readonly Vector2 knockback;public readonly Vector3 source;
        public DamageHit(int amount,bool critical,Vector2 knockback,Vector3 source,int attackID)
        {this.amount=amount;this.critical=critical;this.knockback=knockback;this.source=source;this.attackID=attackID;}
    }
    public interface IDungeonDamageable {bool ReceiveHit(DamageHit hit);}
    public sealed class SwingHitRegistry
    {
        readonly HashSet<int> hit=new();
        public void Begin()=>hit.Clear();
        public bool TryHit(int id)=>hit.Add(id);
    }
    [DefaultExecutionOrder(150)]
    public sealed class PlayerCombatController : MonoBehaviour
    {
        public bool IsAttacking {get;private set;}
        public float Progress=>IsAttacking?Mathf.Clamp01((Time.time-started)/weapon.attackDuration):0;
        public int AttackID {get;private set;}
        public WeaponData Equipped=>owner!=null&&owner.Hotbar!=null?owner.Hotbar.GetSelectedItem() as WeaponData:null;
        public Vector2 AttackDirection {get;private set;}
        DungeonPlayer owner;PlayerMovement movement;PlayerFarmActions farming;PlayerHeldItem held;Animator animator;
        Transform pivot;SpriteRenderer blade;LineRenderer arc;Material arcMaterial;AudioSource audioSource;
        readonly Collider2D[] hits=new Collider2D[64];readonly SwingHitRegistry registry=new();
        WeaponData weapon;float started,nextAttack;int damage;bool critical;
        void Awake()
        {
            owner=GetComponent<DungeonPlayer>();movement=GetComponent<PlayerMovement>();farming=GetComponent<PlayerFarmActions>();held=GetComponent<PlayerHeldItem>();animator=GetComponent<Animator>();
            pivot=new GameObject("Sword swing pivot").transform;pivot.SetParent(transform,false);
            blade=new GameObject("Equipped sword").AddComponent<SpriteRenderer>();blade.transform.SetParent(pivot,false);blade.transform.localPosition=new Vector3(.52f,0);
            blade.transform.localRotation=Quaternion.Euler(0,0,-45);blade.sortingLayerName="NguoiChoi";blade.enabled=false;
            arc=new GameObject("Pixel slash arc").AddComponent<LineRenderer>();arc.transform.SetParent(transform,false);
            arc.useWorldSpace=false;arc.positionCount=12;arc.startWidth=.10f;arc.endWidth=.025f;arc.numCapVertices=0;arc.numCornerVertices=0;
            arcMaterial=new Material(Shader.Find("Sprites/Default"));arc.sharedMaterial=arcMaterial;arc.sortingLayerName="NguoiChoi";arc.sortingOrder=20;arc.enabled=false;
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;audioSource.spatialBlend=0;audioSource.volume=.26f;
        }
        void Update()
        {
            if(owner==null)owner=GetComponent<DungeonPlayer>();
            if(IsAttacking)
            {
                if(DungeonPlayer.ControlBlocked){CancelAttack();return;}
                float t=Progress;if(t>=1){CancelAttack();return;}
                if(t>=.28f&&t<=.68f)ApplyHits();return;
            }
            bool click=Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame;
            bool key=Keyboard.current!=null&&Keyboard.current.spaceKey.wasPressedThisFrame;
            if(!click&&!key)return;
            if(click&&EventSystem.current!=null&&EventSystem.current.IsPointerOverGameObject())return;
            Vector2 direction=movement!=null?movement.Facing:Vector2.down;
            if(click&&Camera.main!=null)
            {var screen=Mouse.current.position.ReadValue();var p=Camera.main.ScreenToWorldPoint(new Vector3(screen.x,screen.y,-Camera.main.transform.position.z));direction=p-transform.position;}
            TryAttack(direction);
        }
        public bool TryAttack(Vector2 direction,float? testRoll=null)
        {
            var selected=Equipped;
            if(selected==null||owner==null||!owner.Ready||IsAttacking||Time.time<nextAttack||DungeonPlayer.ControlBlocked||farming!=null&&farming.IsBusy||Time.timeScale<=0)return false;
            weapon=selected;IsAttacking=true;started=Time.time;nextAttack=started+weapon.attackDuration+.035f;AttackID++;
            registry.Begin();movement?.Face(direction);AttackDirection=movement!=null?movement.Facing:direction.normalized;
            damage=weapon.RollDamage(testRoll??Random.value,out critical);
            if(animator!=null){animator.SetBool("isWalking",false);animator.SetFloat("InputX",0);animator.SetFloat("InputY",0);}
            held?.SetCombatActive(true);blade.sprite=weapon.icon;blade.enabled=true;blade.sortingOrder=AttackDirection.y>0?-2:8;
            if(owner.content.swing!=null)audioSource.PlayOneShot(owner.content.swing);
            var rb=GetComponent<Rigidbody2D>();if(rb!=null)rb.linearVelocity=Vector2.zero;
            return true;
        }
        void LateUpdate()
        {
            if(!IsAttacking)return;
            float t=Progress,baseAngle=Mathf.Atan2(AttackDirection.y,AttackDirection.x)*Mathf.Rad2Deg;
            float phase=t<.25f?Mathf.Lerp(-100,-120,t/.25f):t<.68f?Mathf.Lerp(-120,100,(t-.25f)/.43f):Mathf.Lerp(100,80,(t-.68f)/.32f);
            pivot.localPosition=new Vector3(AttackDirection.x*.13f,AttackDirection.y*.12f-.04f);
            pivot.localRotation=Quaternion.Euler(0,0,baseAngle+phase);
            arc.enabled=t>=.28f&&t<=.68f;
            float end=(baseAngle+phase)*Mathf.Deg2Rad;
            for(int i=0;i<12;i++){float a=end-Mathf.Lerp(1.0f,0,i/11f);arc.SetPosition(i,new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*(weapon.range*.85f)+new Vector3(0,-.04f));}
            arc.startColor=new Color(1,.89f,.55f,0);arc.endColor=critical?new Color(1,.65f,.15f,.9f):new Color(.93f,.97f,1,.85f);
        }
        void ApplyHits()
        {
            Vector2 origin=transform.position;
            int count=Physics2D.OverlapCircle(origin,weapon.range,new ContactFilter2D{useTriggers=true},hits);
            for(int i=0;i<count;i++)
            {
                var hit=hits[i];if(hit==null||hit.transform.IsChildOf(transform))continue;
                var enemy=hit.GetComponentInParent<DungeonEnemy>();var rock=hit.GetComponentInParent<DungeonRock>();
                Component target=enemy!=null?(Component)enemy:rock;
                if(target==null)continue;
                Vector2 delta=(Vector2)target.transform.position-origin;
                if(delta.magnitude>weapon.range+.15f||Vector2.Dot(delta.normalized,AttackDirection)<.15f)continue;
                if(DungeonManager.Instance!=null&&!DungeonManager.Instance.ClearLine(origin,target.transform.position))continue;
                if(!registry.TryHit(target.GetInstanceID()))continue;
                var packet=new DamageHit(damage,critical,delta.normalized*weapon.knockback,origin,AttackID);
                bool accepted=enemy!=null?enemy.ReceiveHit(packet):rock.ReceiveHit(packet);
                if(!accepted)continue;
                CombatEffects.Show(target.transform.position,damage,critical);
                var clip=critical?owner.content.critical:owner.content.hit;if(clip!=null)audioSource.PlayOneShot(clip);
            }
        }
        public void CancelAttack(){IsAttacking=false;if(blade!=null)blade.enabled=false;if(arc!=null)arc.enabled=false;held?.SetCombatActive(false);}
        void OnDisable()=>CancelAttack();
        void OnDestroy(){if(arcMaterial!=null)Destroy(arcMaterial);}
    }
}
