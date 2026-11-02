using TMPro;
using UnityEngine;

namespace KawaiiCollider
{
    public class UIManager : MonoBehaviour
    {
        [SerializeField]
        private MeshColldier SelectedObject;
        [SerializeField]
        private KawaiiRigidbody SelectedRigidBody;

        [SerializeField]
        private TMP_Text text;

        void Update()
        {
            if (Input.GetMouseButtonDown(0))
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);

                if (Physics.Raycast(ray, out RaycastHit hitInfo))
                {
                    GameObject obj = hitInfo.collider.gameObject;

                    if (!obj.TryGetComponent(out SelectedRigidBody))
                    {
                        Debug.Log("Rigidbody not found");
                    }
                    if (!obj.TryGetComponent(out SelectedObject))
                    {
                        Debug.Log("ColliderBase not found");
                    }
                }
                else
                {
                    SelectedRigidBody = null;
                    SelectedObject = null;
                }
            }

            if (SelectedRigidBody != null && text != null)
            {
                text.text = $"Mass : {SelectedRigidBody.Mass} " +
                    $"\n Velocity : {SelectedRigidBody.Velocity} " +
                    $"\n Force : {SelectedRigidBody.Forces} " +
                    $"\n Torques : {SelectedRigidBody.Torques}" +
                    $"\n Angular vel : {SelectedRigidBody.AngularVelocity}";
            }
            else
            {
                text.text = "No rigidbody selected";
            }
        }
    }
}
