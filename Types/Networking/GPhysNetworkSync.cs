namespace GPhys.Types.Networking
{
    // Work on this later

    /*  public class GPhysNetworkSync : MonoBehaviourPunCallbacks, IOnEventCallback
      {
          public static GPhysNetworkSync Instance { get; private set; }

          private Dictionary<int, GameObject> networkedObjects = new Dictionary<int, GameObject>();
          private List<SpawnedObjectData> spawnedObjects = new List<SpawnedObjectData>();

          private ExitGames.Client.Photon.Hashtable customProps = new ExitGames.Client.Photon.Hashtable();

          private void Awake()
          {
              if (Instance == null)
              {
                  Instance = this;
                  DontDestroyOnLoad(gameObject);

                  var go = new GameObject("GPhysNetworkSync");
                  DontDestroyOnLoad(go);
              }
              else
              {
                  Destroy(gameObject);
              }
          }

          private void OnEnable()
          {
              PhotonNetwork.AddCallbackTarget(this);
          }

          private void OnDisable()
          {
              PhotonNetwork.RemoveCallbackTarget(this);
          }

          #region Spawning Methods

          public GameObject SpawnNetworkedObject(Plugin.NetworkedObjectType objectType, Vector3 position, Quaternion rotation, object[] additionalData = null)
          {
              int networkId = Plugin.Instance.GetNextNetworkId();

              GameObject spawnedObject = null;

              switch (objectType)
              {
                  case Plugin.NetworkedObjectType.PhysicObject:
                      int prefabIndex = additionalData != null ? (int)additionalData[0] : 0;
                      spawnedObject = SpawnNetworkedPhysicObject(prefabIndex, position, rotation, networkId);
                      break;

                  case Plugin.NetworkedObjectType.PhysGun:
                      spawnedObject = SpawnNetworkedPhysGun(position, rotation, networkId);
                      break;

                  case Plugin.NetworkedObjectType.ToolGun:
                      spawnedObject = SpawnNetworkedToolGun(position, rotation, networkId);
                      break;

                  case Plugin.NetworkedObjectType.Bomb:
                      spawnedObject = SpawnNetworkedBomb(position, rotation, networkId);
                      break;

                  case Plugin.NetworkedObjectType.Headcrab:
                      HeadcrabType headcrabType = additionalData != null ? (HeadcrabType)additionalData[0] : HeadcrabType.Normal;
                      spawnedObject = SpawnNetworkedHeadcrab(position, rotation, networkId, headcrabType);
                      break;

                  case Plugin.NetworkedObjectType.Houndeye:
                      spawnedObject = SpawnNetworkedHoundeye(position, rotation, networkId);
                      break;

                  case Plugin.NetworkedObjectType.BullSquid:
                      spawnedObject = SpawnNetworkedBullSquid(position, rotation, networkId);
                      break;

                  case Plugin.NetworkedObjectType.Airboat:
                      spawnedObject = SpawnNetworkedAirboat(position, rotation, networkId);
                      break;
              }

              if (spawnedObject != null)
              {
                  RegisterNetworkedObject(networkId, spawnedObject, objectType, position, rotation, additionalData);
                  UpdateCustomProperties();
              }

              return spawnedObject;
          }

          private GameObject SpawnNetworkedPhysicObject(int prefabIndex, Vector3 position, Quaternion rotation, int networkId)
          {
              GameObject prefab = Plugin.Instance.GetPrefab(prefabIndex);
              if (prefab == null) return null;

              GameObject obj = Instantiate(prefab, position, rotation);
              obj.AddComponent<Types.PhysicObject>();

              var networkedObj = obj.AddComponent<NetworkedObject>();
              networkedObj.networkId = networkId;
              networkedObj.objectType = Plugin.NetworkedObjectType.PhysicObject;
              networkedObj.ownerActorNumber = PhotonNetwork.LocalPlayer.ActorNumber;

              var physicObj = obj.GetComponent<Types.PhysicObject>();
              physicObj.source = obj.GetComponent<AudioSource>();
              physicObj.rb = obj.GetComponent<Rigidbody>();

              return obj;
          }

          private GameObject SpawnNetworkedPhysGun(Vector3 position, Quaternion rotation, int networkId)
          {
              GameObject physGun = Instantiate(Plugin.Instance.PhysGunPrefab, position, rotation);

              var networkedObj = physGun.AddComponent<NetworkedObject>();
              networkedObj.networkId = networkId;
              networkedObj.objectType = Plugin.NetworkedObjectType.PhysGun;
              networkedObj.ownerActorNumber = PhotonNetwork.LocalPlayer.ActorNumber;

              physGun.AddComponent<Types.PhysGun>();
              var physGunComp = physGun.GetComponent<Types.PhysGun>();
              physGunComp.gunPoint = physGun.transform.GetChild(1);
              physGunComp.lineRenderer = physGun.GetComponentInChildren<LineRenderer>();
              physGun.AddComponent<Types.DevHoldable>();

              return physGun;
          }

          #endregion Spawning Methods

          #region Event Handling

          public void OnEvent(EventData photonEvent)
          {
              switch (photonEvent.Code)
              {
                  case Plugin.SPAWN_OBJECT_EVENT:
                      HandleSpawnEvent(photonEvent);
                      break;

                  case Plugin.DESTROY_OBJECT_EVENT:
                      HandleDestroyEvent(photonEvent);
                      break;

                  case Plugin.UPDATE_TRANSFORM_EVENT:
                      HandleTransformUpdate(photonEvent);
                      break;

                  case Plugin.PHYSICS_INTERACTION_EVENT:
                      HandlePhysicsInteraction(photonEvent);
                      break;

                  case Plugin.AI_STATE_UPDATE_EVENT:
                      HandleAIStateUpdate(photonEvent);
                      break;

                  case Plugin.WEAPON_ACTION_EVENT:
                      HandleWeaponAction(photonEvent);
                      break;

                  case Plugin.VEHICLE_UPDATE_EVENT:
                      HandleVehicleUpdate(photonEvent);
                      break;

                  case Plugin.EXPLOSION_EVENT:
                      HandleExplosion(photonEvent);
                      break;

                  case Plugin.ACID_SPIT_EVENT:
                      HandleAcidSpit(photonEvent);
                      break;
              }
          }

          private void HandleSpawnEvent(EventData photonEvent)
          {
              object[] data = photonEvent.CustomData as object[];
              if (data == null || data.Length < 5) return;

              Plugin.NetworkedObjectType objectType = (Plugin.NetworkedObjectType)(int)data[0];
              int networkId = (int)data[1];
              Vector3 position = (Vector3)data[2];
              Quaternion rotation = (Quaternion)data[3];
              int ownerActorNumber = (int)data[4];

              if (ownerActorNumber == PhotonNetwork.LocalPlayer.ActorNumber) return;

              object[] additionalData = data.Length > 5 ? new object[] { data[5] } : null;

              GameObject spawnedObject = SpawnNetworkedObject(objectType, position, rotation, additionalData);
              if (spawnedObject != null)
              {
                  var networkedObj = spawnedObject.GetComponent<NetworkedObject>();
                  if (networkedObj != null)
                  {
                      networkedObj.ownerActorNumber = ownerActorNumber;
                  }
              }
          }

          private void HandleTransformUpdate(EventData photonEvent)
          {
              object[] data = photonEvent.CustomData as object[];
              if (data == null || data.Length < 8) return;

              int networkId = (int)data[0];
              Vector3 position = (Vector3)data[1];
              Quaternion rotation = (Quaternion)data[2];
              Vector3 velocity = (Vector3)data[3];
              Vector3 angularVelocity = (Vector3)data[4];
              bool hasPos = (bool)data[5];
              bool hasRot = (bool)data[6];
              bool hasPhysics = (bool)data[7];

              if (networkedObjects.TryGetValue(networkId, out GameObject obj))
              {
                  var networkedObj = obj.GetComponent<NetworkedObject>();
                  if (networkedObj != null)
                  {
                      networkedObj.ReceiveTransformUpdate(position, rotation, velocity, angularVelocity, hasPos, hasRot, hasPhysics);
                  }
              }
          }

          #endregion Event Handling

          #region Custom Properties

          public void UpdateCustomProperties()
          {
              customProps["gphys_objects"] = SerializeSpawnedObjects();
              PhotonNetwork.LocalPlayer.SetCustomProperties(customProps);
          }

          private string SerializeSpawnedObjects()
          {
              return JsonUtility.ToJson(new SerializableObjectList { objects = spawnedObjects.ToArray() });
          }

          public void LoadFromCustomProperties(Photon.Realtime.Player player)
          {
              if (player.CustomProperties.TryGetValue("gphys_objects", out object objectsData))
              {
                  string json = objectsData.ToString();
                  var objectList = JsonUtility.FromJson<SerializableObjectList>(json);

                  foreach (var objData in objectList.objects)
                  {
                      SpawnNetworkedObject(objData.ObjectType, objData.Position, objData.Rotation, objData.AdditionalData);
                  }
              }
          }

          #endregion Custom Properties

          #region Utility Methods

          private void RegisterNetworkedObject(int networkId, GameObject obj, Plugin.NetworkedObjectType objectType, Vector3 position, Quaternion rotation, object[] additionalData)
          {
              networkedObjects[networkId] = obj;

              spawnedObjects.Add(new SpawnedObjectData
              {
                  NetworkId = networkId,
                  ObjectType = objectType,
                  Position = position,
                  Rotation = rotation,
                  AdditionalData = additionalData
              });
          }

          #endregion Utility Methods

          [Serializable]
          public struct SpawnedObjectData
          {
              public int NetworkId;
              public Plugin.NetworkedObjectType ObjectType;
              public Vector3 Position;
              public Quaternion Rotation;
              public object[] AdditionalData;
          }

          [Serializable]
          public class SerializableObjectList
          {
              public SpawnedObjectData[] objects;
          }
      } */
}