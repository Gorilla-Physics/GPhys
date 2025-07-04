using UnityEngine;
using Photon.Pun;
using ExitGames.Client.Photon;
using System.Collections;

namespace GPhys.Types.Networking
{
    /*public class NetworkedObject : MonoBehaviour
    {
        [Header("Network Settings")]
        public int networkId;
        public int ownerActorNumber;
        public NetworkedObjectType objectType;
        
        [Header("Sync Settings")]
        public bool syncPosition = true;
        public bool syncRotation = true;
        public bool syncPhysics = true;
        public float sendRate = 20f;    
        
        private Vector3 networkPosition;
        private Quaternion networkRotation;
        private Vector3 networkVelocity;
        private Vector3 networkAngularVelocity;
        
        private float lastSendTime;
        private Rigidbody rb;

        private void Start()
        {
            rb = GetComponent<Rigidbody>();
            
            if (PhotonNetwork.IsMasterClient && ownerActorNumber == 0)
            {
                ownerActorNumber = PhotonNetwork.LocalPlayer.ActorNumber;
                SendNetworkedSpawn();
            }
            
            StartCoroutine(NetworkUpdateLoop());
        }

        public void SendNetworkedSpawn()
        {
            object[] content = new object[]
            {
                (int)objectType,
                networkId,
                transform.position,
                transform.rotation,
                ownerActorNumber
            };
            
            PhotonNetwork.RaiseEvent(Plugin.SPAWN_OBJECT_EVENT, content, 
                new RaiseEventOptions { Receivers = ReceiverGroup.Others }, 
                SendOptions.SendReliable);
        }

        public void SendNetworkedDestroy()
        {
            object[] content = new object[] { networkId };
            
            PhotonNetwork.RaiseEvent(Plugin.DESTROY_OBJECT_EVENT, content,
                new RaiseEventOptions { Receivers = ReceiverGroup.Others },
                SendOptions.SendReliable);
        }

        private IEnumerator NetworkUpdateLoop()
        {
            while (gameObject != null)
            {
                if (ownerActorNumber == PhotonNetwork.LocalPlayer.ActorNumber && 
                    Time.time - lastSendTime >= 1f / sendRate)
                {
                    SendTransformUpdate();
                    lastSendTime = Time.time;
                }
                
                yield return new WaitForSeconds(1f / sendRate);
            }
        }

        private void SendTransformUpdate()
        {
            if (!syncPosition && !syncRotation && !syncPhysics) return;

            object[] content = new object[]
            {
                networkId,
                syncPosition ? transform.position : Vector3.zero,
                syncRotation ? transform.rotation : Quaternion.identity,
                syncPhysics && rb ? rb.velocity : Vector3.zero,
                syncPhysics && rb ? rb.angularVelocity : Vector3.zero,
                syncPosition,
                syncRotation,
                syncPhysics
            };

            PhotonNetwork.RaiseEvent(Plugin.UPDATE_TRANSFORM_EVENT, content,
                new RaiseEventOptions { Receivers = ReceiverGroup.Others },
                SendOptions.SendUnreliable);
        }

        public void ReceiveTransformUpdate(Vector3 pos, Quaternion rot, Vector3 vel, Vector3 angVel, bool hasPos, bool hasRot, bool hasPhysics)
        {
            if (ownerActorNumber == PhotonNetwork.LocalPlayer.ActorNumber) return;

            if (hasPos) networkPosition = pos;
            if (hasRot) networkRotation = rot;
            if (hasPhysics)
            {
                networkVelocity = vel;
                networkAngularVelocity = angVel;
            }
        }

        private void Update()
        {
            if (ownerActorNumber != PhotonNetwork.LocalPlayer.ActorNumber)
            {
                if (syncPosition)
                    transform.position = Vector3.Lerp(transform.position, networkPosition, Time.deltaTime * 10f);
                if (syncRotation)
                    transform.rotation = Quaternion.Lerp(transform.rotation, networkRotation, Time.deltaTime * 10f);
                
                if (syncPhysics && rb)
                {
                    rb.velocity = Vector3.Lerp(rb.velocity, networkVelocity, Time.deltaTime * 5f);
                    rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, networkAngularVelocity, Time.deltaTime * 5f);
                }
            }
        }

        private void OnDestroy()
        {
            if (ownerActorNumber == PhotonNetwork.LocalPlayer.ActorNumber)
            {
                SendNetworkedDestroy();
            }
        }
    }*/
}
