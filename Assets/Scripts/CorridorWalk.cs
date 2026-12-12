using UnityEngine;
[RequireComponent(typeof(CharacterController))]
public sealed class CorridorWalk : MonoBehaviour
{
    public Transform view;
    public float speed = 2.25f, mouseSensitivity = 2.1f;
    CharacterController body;
    float pitch, vertical;
    Vector3 velocity;
    void Awake() { body=GetComponent<CharacterController>(); }
    void Start() { Lock(true); }
    void Lock(bool value) { Cursor.lockState=value?CursorLockMode.Locked:CursorLockMode.None; Cursor.visible=!value; }
    void OnDisable() { Lock(false); }
    void Update()
    {
        if(Input.GetKeyDown(KeyCode.Escape)) Lock(false);
        if(Cursor.lockState!=CursorLockMode.Locked) { if(Input.GetMouseButtonDown(0)) Lock(true); return; }
        transform.Rotate(0,Input.GetAxisRaw("Mouse X")*mouseSensitivity,0);
        pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*mouseSensitivity,-82,82);
        if(view) view.localRotation=Quaternion.Euler(pitch,0,0);
        float x=(Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0);
        float z=(Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0);
        Vector3 target=transform.TransformDirection(Vector3.ClampMagnitude(new Vector3(x,0,z),1))*speed;
        velocity=Vector3.MoveTowards(velocity,target,12*Time.deltaTime);
        vertical=body.isGrounded?-1.5f:Mathf.Max(vertical-18*Time.deltaTime,-20);
        body.Move((velocity+Vector3.up*vertical)*Time.deltaTime);
    }
}
