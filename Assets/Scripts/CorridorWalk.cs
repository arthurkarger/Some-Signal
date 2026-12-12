using UnityEngine;
[RequireComponent(typeof(CharacterController))]
public sealed class CorridorWalk : MonoBehaviour
{
    public Transform view;
    public float speed=2.25f, mouseSensitivity=2.1f;
    CharacterController body;
    float pitch, vertical;
    Vector3 velocity;
    int moveId=-1, lookId=-1;
    Vector2 origin, move;
    void Awake(){body=GetComponent<CharacterController>();}
    void Start(){Application.targetFrameRate=60; if(!Application.isMobilePlatform) Lock(true);}
    void Lock(bool value){Cursor.lockState=value?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!value;}
    void OnDisable(){if(!Application.isMobilePlatform)Lock(false);ResetTouch();}
    void OnApplicationFocus(bool focused){if(!focused)ResetTouch();}
    void ResetTouch(){moveId=lookId=-1;move=Vector2.zero;}
    void Update(){
        Vector2 direction, look;
        if(Application.isMobilePlatform){
            move=Vector2.zero;look=Vector2.zero;
            bool hasMove=false,hasLook=false;
            float radius=Mathf.Max(50,Screen.height*.14f);
            for(int i=0;i<Input.touchCount;i++){
                Touch t=Input.GetTouch(i);
                if(t.phase==TouchPhase.Began){
                    if(t.position.x<Screen.width*.45f && moveId<0){moveId=t.fingerId;origin=t.position;}
                    else if(t.position.x>=Screen.width*.45f && lookId<0)lookId=t.fingerId;
                }
                if(t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled){
                    if(t.fingerId==moveId)moveId=-1;
                    if(t.fingerId==lookId)lookId=-1;
                    continue;
                }
                if(t.fingerId==moveId){hasMove=true;move=Vector2.ClampMagnitude((t.position-origin)/radius,1);}
                if(t.fingerId==lookId){hasLook=true;look=t.deltaPosition*(125f/Mathf.Max(1,Screen.height));}
            }
            if(!hasMove)moveId=-1;if(!hasLook)lookId=-1;
            direction=move;
        }else{
            if(Input.GetKeyDown(KeyCode.Escape))Lock(false);
            if(Cursor.lockState!=CursorLockMode.Locked){if(Input.GetMouseButtonDown(0))Lock(true);return;}
            look=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*mouseSensitivity;
            direction=new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),(Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
        }
        transform.Rotate(0,look.x,0);
        pitch=Mathf.Clamp(pitch-look.y,-82,82);
        if(view)view.localRotation=Quaternion.Euler(pitch,0,0);
        Vector3 target=transform.TransformDirection(Vector3.ClampMagnitude(new Vector3(direction.x,0,direction.y),1))*speed;
        velocity=Vector3.MoveTowards(velocity,target,12*Time.deltaTime);
        vertical=body.isGrounded?-1.5f:Mathf.Max(vertical-18*Time.deltaTime,-20);
        body.Move((velocity+Vector3.up*vertical)*Time.deltaTime);
    }
    void OnGUI(){
        if(!Application.isMobilePlatform||Event.current.type!=EventType.Repaint)return;
        float r=Screen.height*.10f;
        Vector2 p=moveId<0?new Vector2(Screen.width*.15f,Screen.height*.23f):origin;
        p.y=Screen.height-p.y;
        GUI.color=new Color(1,1,1,.35f);
        GUI.Box(new Rect(p.x-r,p.y-r,r*2,r*2),"");
        Vector2 q=p+new Vector2(move.x,-move.y)*r*.65f;
        GUI.Box(new Rect(q.x-r*.32f,q.y-r*.32f,r*.64f,r*.64f),"");
        GUI.color=Color.white;
    }
}
