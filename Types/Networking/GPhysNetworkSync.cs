using System;
using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon;
using UnityEngine;

namespace GPhys.Types.Networking
{
    public class GPhysNetworkSync : MonoBehaviour
    {
        public static GPhysNetworkSync Instance { get; private set; }

        private List<SpawnedObjectData> spawnedObjects = new List<SpawnedObjectData>();

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void OnEnable()
        {
            PhotonNetwork.NetworkingClient.EventReceived += OnPhotonEvent;
            PhotonNetwork.AddCallbackTarget(this);
        }

        private void OnDisable()
        {
            PhotonNetwork.NetworkingClient.EventReceived -= OnPhotonEvent;
            PhotonNetwork.RemoveCallbackTarget(this);
        }

        public void RegisterSpawn(int prefabIndex, Vector3 position, Quaternion rotation)
        {
            spawnedObjects.Add(new SpawnedObjectData
            {
                PrefabIndex = prefabIndex,
                Position = position,
                Rotation = rotation
            });
        }

        public void SyncToNewPlayer(int targetActorNumber)
        {
            Debug.Log($"[GPhysNetworkSync] Syncing {spawnedObjects.Count} objects to player {targetActorNumber}");
            foreach (var obj in spawnedObjects)
            {
                object[] content = new object[]
                {
                    obj.PrefabIndex,
                    obj.Position,
                    obj.Rotation
                };
                RaiseEventOptions options = new RaiseEventOptions
                {
                    TargetActors = new int[] { targetActorNumber }
                };
                PhotonNetwork.RaiseEvent(71, content, options, SendOptions.SendReliable);
            }
        }

        private void OnPhotonEvent(EventData photonEvent)
        {
            if (photonEvent.Code == 71)
            {
                object[] data = photonEvent.CustomData as object[];
                if (data == null || data.Length < 3)
                {
                    Debug.LogError("[GPhysNetworkSync] Received malformed sync event.");
                    return;
                }

                int prefabIndex = (int)data[0];
                Vector3 position = (Vector3)data[1];
                Quaternion rotation = (Quaternion)data[2];

                Debug.Log($"[GPhysNetworkSync] Received sync event: prefabIndex={prefabIndex}, pos={position}, rot={rotation}");

                Plugin.Instance.SpawnPhysicObject(Plugin.Instance.GetPrefab(prefabIndex), position, rotation);
            }
        }

        [Serializable]
        public struct SpawnedObjectData
        {
            public int PrefabIndex;
            public Vector3 Position;
            public Quaternion Rotation;
        }
    }
}
