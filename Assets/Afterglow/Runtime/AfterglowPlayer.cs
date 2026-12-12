using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
namespace Afterglow {
[RequireComponent(typeof(CharacterController))]
public class AfterglowPlayer : MonoBehaviour {
 public float speed=5, jumpHeight=2, gravity=-25, attackCooldown=.65f, attackRange=1.65f, verticalTolerance=1.1f;
 public int maxHealth=10, damage=1;
 public Transform visual;
 public Animator animator;
 public int Health {get;private set;} public int Experience {get;private set;}
 public Vector3 Facing {get;private set;}=Vector3.right;
 public float VerticalSpeed=>velocityY; public bool Grounded=>controller.isGrounded;
 public string AnimationState {get;private set;}
 /// <summary>Entrada de movimiento del último cuadro (para mecanismos como el carro).</summary>
 public Vector2 MoveInput {get;private set;}
 public bool Dead {get;private set;}
 CharacterController controller; SpriteRenderer[] sprites; float velocityY,nextAttack,attackEnd,impactAt,invulnerableUntil; bool impactPending,jumpRequested,attackRequested;
 InputAction jumpAction,attackAction;
 Afterglow.M01.M01PlayerRules worldOne;
 // The verification driver uses the same movement/attack path as the keyboard.
 [HideInInspector] public bool testControl; [HideInInspector] public Vector2 testMove; [HideInInspector] public bool testJump,testAttack;
 void Awake(){worldOne=GetComponent<Afterglow.M01.M01PlayerRules>();controller=GetComponent<CharacterController>();sprites=visual.GetComponentsInChildren<SpriteRenderer>();Health=AfterglowDoor.HasTravelState?AfterglowDoor.TravelHealth:maxHealth;Experience=AfterglowDoor.HasTravelState?AfterglowDoor.TravelExperience:0;AfterglowDoor.HasTravelState=false;}
 void OnEnable(){jumpAction=new InputAction("Jump",InputActionType.Button,"<Keyboard>/space");attackAction=new InputAction("Attack",InputActionType.Button,"<Keyboard>/x");jumpAction.performed+=_=>jumpRequested=true;attackAction.performed+=_=>attackRequested=true;jumpAction.Enable();attackAction.Enable();}
 void OnDisable(){jumpAction?.Dispose();attackAction?.Dispose();jumpRequested=attackRequested=false;}
 void Update(){
  if(Dead)return;
  if(worldOne && worldOne.BlocksControl){jumpRequested=attackRequested=false;MoveInput=Vector2.zero;SettleWhileBlocked();return;}
  var k=Keyboard.current; if(k!=null&&k.f9Key.wasPressedThisFrame)AfterglowHitbox.ShowVolumes=!AfterglowHitbox.ShowVolumes;
  Vector2 move=Vector2.zero; bool jump=false,attack=false;
  if(testControl){move=testMove;jump=testJump;attack=testAttack;testJump=testAttack=false;}
  // 23 nov (diseñador): WASD además de las flechas.
  else if(k!=null){move=new Vector2((k.rightArrowKey.isPressed||k.dKey.isPressed?1:0)-(k.leftArrowKey.isPressed||k.aKey.isPressed?1:0),(k.upArrowKey.isPressed||k.wKey.isPressed?1:0)-(k.downArrowKey.isPressed||k.sKey.isPressed?1:0));jump=jumpRequested;attack=attackRequested;}
  jumpRequested=attackRequested=false;
  move=Vector2.ClampMagnitude(move,1); MoveInput=move; Vector3 horizontal=new Vector3(move.x,0,move.y);
  // La dirección pulsada orienta el golpe aunque el ataque detenga el paso en ese mismo fotograma.
  if(worldOne && attack && horizontal.sqrMagnitude>.01f && Time.time>=nextAttack){Facing=horizontal.normalized;if(Mathf.Abs(move.x)>.01f){var vs=visual.localScale;vs.x=Mathf.Abs(vs.x)*Mathf.Sign(move.x);visual.localScale=vs;}}
  if(worldOne && attack && Time.time>=nextAttack && worldOne.CanAttack(controller.isGrounded)){worldOne.RegisterAttack();Afterglow.UI.AgAudio.Sfx("pico_swing");nextAttack=Time.time+worldOne.AttackInterval;attackEnd=Time.time+worldOne.AttackInterval;impactAt=Time.time+.15f;impactPending=true;Play("Attack");}
  if(worldOne && Time.time<attackEnd && !worldOne.walkingAttackUnlocked){horizontal=Vector3.zero;move=Vector2.zero;jump=false;}
  else if(worldOne && Time.time<attackEnd)horizontal*=.7f; // Pico en marcha: 70 % de velocidad
  if(horizontal.sqrMagnitude>.01f)Facing=horizontal.normalized;
  if(controller.isGrounded && velocityY<0)velocityY=-2;
  // 1 dic (diseñador, plataformas giratorias de N4): la plataforma mueve a la protagonista y CharacterController deja de
  // marcarla en el suelo ese fotograma; Espacio se perdía. Margen de 0,12 s en el suelo y en la pulsación.
  if(jump)jumpBufferedAt=Time.time;
  bool canJump=controller.isGrounded||(Time.time-groundedAt<.12f&&velocityY<=0);
  if(Time.time-jumpBufferedAt<.12f && canJump && !(worldOne&&Time.time<attackEnd&&!worldOne.walkingAttackUnlocked)){jumpBufferedAt=-1;groundedAt=-1;velocityY=Mathf.Sqrt(-2*gravity*jumpHeight);if(worldOne)Afterglow.UI.AgAudio.Sfx("salto");}
  bool wasGrounded=controller.isGrounded;float fallSpeed=velocityY;
  velocityY+=gravity*Time.deltaTime;
  controller.Move((horizontal*speed+Vector3.up*velocityY)*Time.deltaTime);
  // 30 nov: aterrizaje audible solo tras una caída real (no al bajar un escalón).
  if(worldOne&&!wasGrounded&&controller.isGrounded&&fallSpeed<-6f)Afterglow.UI.AgAudio.Sfx("aterrizaje");
  if(controller.isGrounded)groundedAt=Time.time;
  if(Mathf.Abs(move.x)>.01f){var s=visual.localScale;s.x=Mathf.Abs(s.x)*Mathf.Sign(move.x);visual.localScale=s;}
  if(!worldOne && attack && Time.time>=nextAttack){nextAttack=Time.time+attackCooldown;attackEnd=Time.time+.6f;impactAt=Time.time+.22f;impactPending=true;Play("Attack");}
  if(impactPending && Time.time>=impactAt){impactPending=false;StrikeCount++;Strike();}
  if(Time.time>=attackEnd)Play(controller.isGrounded?(move.sqrMagnitude>.01f?"Walk":"Idle"):(velocityY>0?"Jump":"Falling"));
  if(!worldOne && transform.position.y < -8)Die();
 }
 /// <summary>
 /// 1 dic (diseñador, imagen 11): durante un cambio de escena o una escena guionizada la figura se quedaba en la pose del
 /// último fotograma (cayendo, saltando o caminando), porque el control se bloquea y la animación no se actualiza. Con suelo
 /// debajo vuelve a estar de pie, aunque el tiempo esté parado.
 /// </summary>
 void SettleWhileBlocked(){
  if(AnimationState!="Falling"&&AnimationState!="Jump"&&AnimationState!="Walk")return;
  if(!Physics.Raycast(transform.position+Vector3.up*.3f,Vector3.down,.75f,~0,QueryTriggerInteraction.Ignore))return;
  AnimationState="Idle";if(animator&&animator.isActiveAndEnabled){animator.Play("Idle",0,0);animator.Update(0);}
 }
 void Play(string state){if(AnimationState==state)return;AnimationState=state;animator.CrossFadeInFixedTime(state,.06f,0);}
 void Strike(){
  if(worldOne){
   // GDD 0.5: volumen frontal 1,2 m x 0,8 m contra los colliders reales; una sola aplicación por objetivo y acción.
   var struck=new System.Collections.Generic.HashSet<Object>();
   foreach(var col in AfterglowHitbox.Query(transform.position,Facing,transform,new Color(1f,.85f,.2f,.35f))){
    var rock=col.GetComponentInParent<Afterglow.M01.M01BreakableRock>();
    if(rock&&struck.Add(rock)){rock.Break();Afterglow.UI.AgAudio.Sfx("golpe_roca");continue;}
    var enemy=col.GetComponentInParent<AfterglowEnemy>();
    // Línea de visión a 1,2 m: no la corta el canto de un desnivel de hasta 0,65 m entre atacante y objetivo.
    if(enemy&&!enemy.Defeated&&struck.Add(enemy)&&!Physics.Linecast(transform.position+Vector3.up*1.2f,enemy.transform.position+Vector3.up*1.2f,1<<0,QueryTriggerInteraction.Ignore)){enemy.TakeDamage(worldOne.StrikeDamage());Afterglow.UI.AgAudio.Sfx("golpe_enemigo");}
   }
   LastStrikeTargets=struck.Count;return;}
  foreach(var enemy in FindObjectsByType<AfterglowEnemy>()){
   Vector3 d=enemy.transform.position-transform.position;Vector3 flat=new Vector3(d.x,0,d.z);
   bool inRange=flat.magnitude<=attackRange&&Vector3.Dot(Facing,flat.normalized)>.25f;
   if(!enemy.Defeated && Mathf.Abs(d.y)<=verticalTolerance && inRange && !Physics.Linecast(transform.position+Vector3.up*.8f,enemy.transform.position+Vector3.up*.8f,1<<0))enemy.TakeDamage(damage);
  }}
 /// <summary>Objetivos alcanzados por el último golpe (diagnóstico de pruebas).</summary>
 public int LastStrikeTargets {get;private set;}
 public int StrikeCount {get;private set;}
 /// <summary>14 nov (N4 v3): invulnerabilidad breve tras una presentación de cámara.</summary>
 public void GrantInvulnerability(float seconds){invulnerableUntil=Mathf.Max(invulnerableUntil,Time.time+seconds);}
 public bool TakeDamage(int amount){if(Dead||(worldOne&&worldOne.BlocksControl)||Time.time<invulnerableUntil||amount<=0)return false;int before=Health;Health=Mathf.Max(0,Health-amount);AfterglowDamagePopup.Spawn(transform,before-Health);if(worldOne)worldOne.Progress.Active.health=Health;invulnerableUntil=blinkUntil=Time.time+1;if(worldOne)Afterglow.UI.AgAudio.Sfx("dano");if(Health==0)Die();return true;}
 public void AddExperience(){if(Dead)return;if(worldOne){worldOne.Progress.AddExperience(1);Experience=worldOne.Progress.experience;Health=worldOne.Progress.Active.health;}else Experience++;}
 public bool ApplyWorldOneFallDamage(int amount){if(!worldOne)return false;Health=Mathf.Max(0,Health-amount);worldOne.Progress.Active.health=Health;if(Health==0)Die();return Health>0;}
 public void SynchronizeWorldOneState(){if(worldOne){maxHealth=worldOne.Progress.Active.maxHealth;Health=worldOne.Progress.Active.health;Experience=worldOne.Progress.experience;}}
 public void RestoreWorldOneFacing(Vector3 facing){Facing=facing.normalized;if(Mathf.Abs(Facing.x)>.01f){var scale=visual.localScale;scale.x=Mathf.Abs(scale.x)*Mathf.Sign(Facing.x);visual.localScale=scale;}}
 public void ResetWorldOneBody(bool restoreHealth){Dead=false;velocityY=-2;impactPending=false;attackEnd=nextAttack=0;jumpRequested=attackRequested=false;if(restoreHealth)Health=maxHealth;if(worldOne)worldOne.Progress.Active.health=Health;invulnerableUntil=Time.time+1;ClearBlink();}
 /// <summary>30 nov: al cerrar el menú con Espacio o X no queda un salto o un golpe pendiente.</summary>
 public void ClearPendingInput(){jumpRequested=attackRequested=false;}
 /// <summary>
 /// 1 dic (diseñador): el parpadeo solo sigue a un golpe recibido, no a la invulnerabilidad de llegada o de una presentación.
 /// Antes encendía cada fotograma todos los sprites de la figura (la bolivianita reaparecía jugando con Platicio, y el pico
 /// plano) y, si un diálogo congelaba Update en la fase apagada, la protagonista quedaba invisible toda la conversación.
 /// Ahora apaga solo lo que estaba visible y lo devuelve tal cual.
 /// </summary>
 float blinkUntil,groundedAt=-1,jumpBufferedAt=-1; readonly System.Collections.Generic.List<Renderer> blinkHidden=new System.Collections.Generic.List<Renderer>();
 void LateUpdate(){
  bool off=!Dead&&Time.time<blinkUntil&&((int)(Time.time*14)%2==1)&&!(worldOne&&worldOne.BlocksControl);
  if(off&&blinkHidden.Count==0){foreach(var r in visual.GetComponentsInChildren<Renderer>())if(r.enabled){r.enabled=false;blinkHidden.Add(r);}}
  else if(!off&&blinkHidden.Count>0)ClearBlink();
 }
 public void ClearBlink(){foreach(var r in blinkHidden)if(r)r.enabled=true;blinkHidden.Clear();}
 void Die(){if(Dead)return;Dead=true;impactPending=false;if(worldOne){Afterglow.UI.AgAudio.Sfx("derrota");worldOne.HandleDeath();return;}Invoke(nameof(Restart),1.5f);}
 void Restart(){AfterglowDoor.HasTravelState=false;SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);}
}
}

