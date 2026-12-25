// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    public enum CallBackType
    {
        OnJoinedRoom,
        OnLeftRoom,
        OnPlayerEnteredRoom,
        OnPlayerLeftRoom,
        OnRoomPropertiesUpdate,
        OnPlayerPropertiesUpdate,
        OnMasterClientSwitched,
        OnCreateRoomFailed,
        OnJoinRoomFailed,
        OnJoinRandomFailed,
        OnDisconnected,
        OnConnected,
        OnConnectedToMaster,
        OnCustomAuthenticationResponse,
        OnCustomAuthenticationFailed,
        OnCreatedRoom,
        OnLeftLobby,
        OnJoinedLobby,
    }

    public class GPCallbacks : MonoBehaviourPunCallbacks
    {
        private static GPCallbacks _instance;

        // so theres this class called Singleton that does exactly this. this one already inherits from photon tho so it gets a pass. just this once
        public static GPCallbacks Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("GPCallbacks");
                    _instance = go.AddComponent<GPCallbacks>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        private readonly Dictionary<CallBackType, List<Delegate>> _callbacks = new Dictionary<CallBackType, List<Delegate>>();

        public void AddCallback(CallBackType type, Action callback)
        {
            if (!_callbacks.ContainsKey(type))
                _callbacks[type] = new List<Delegate>();

            _callbacks[type].Add(callback);
        }

        public void AddCallback<T>(CallBackType type, Action<T> callback)
        {
            if (!_callbacks.ContainsKey(type))
                _callbacks[type] = new List<Delegate>();

            _callbacks[type].Add(callback);
        }

        public void AddCallback<T1, T2>(CallBackType type, Action<T1, T2> callback)
        {
            if (!_callbacks.ContainsKey(type))
                _callbacks[type] = new List<Delegate>();

            _callbacks[type].Add(callback);
        }

        private void InvokeCallbacks(CallBackType type)
        {
            if (_callbacks.TryGetValue(type, out var actions))
            {
                foreach (var action in actions)
                {
                    if (action is Action a)
                        a.Invoke();
                }
            }
        }

        private void InvokeCallbacks<T>(CallBackType type, T arg)
        {
            if (_callbacks.TryGetValue(type, out var actions))
            {
                foreach (var action in actions)
                {
                    if (action is Action<T> a)
                        a.Invoke(arg);
                }
            }
        }

        private void InvokeCallbacks<T1, T2>(CallBackType type, T1 arg1, T2 arg2)
        {
            if (_callbacks.TryGetValue(type, out var actions))
            {
                foreach (var action in actions)
                {
                    if (action is Action<T1, T2> a)
                        a.Invoke(arg1, arg2);
                }
            }
        }

        public override void OnJoinedRoom()
        {
            InvokeCallbacks(CallBackType.OnJoinedRoom);
            base.OnJoinedRoom();
        }

        public override void OnLeftRoom()
        {
            InvokeCallbacks(CallBackType.OnLeftRoom);
            base.OnLeftRoom();
        }

        public override void OnPlayerEnteredRoom(Player newPlayer)
        {
            InvokeCallbacks(CallBackType.OnPlayerEnteredRoom);
            InvokeCallbacks(CallBackType.OnPlayerEnteredRoom, newPlayer);
            base.OnPlayerEnteredRoom(newPlayer);
        }

        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            InvokeCallbacks(CallBackType.OnPlayerLeftRoom);
            InvokeCallbacks(CallBackType.OnPlayerLeftRoom, otherPlayer);
            base.OnPlayerLeftRoom(otherPlayer);
        }

        public override void OnRoomPropertiesUpdate(ExitGames.Client.Photon.Hashtable propertiesThatChanged)
        {
            InvokeCallbacks(CallBackType.OnRoomPropertiesUpdate);
            InvokeCallbacks(CallBackType.OnRoomPropertiesUpdate, propertiesThatChanged);
            base.OnRoomPropertiesUpdate(propertiesThatChanged);
        }

        public override void OnPlayerPropertiesUpdate(Player targetPlayer, ExitGames.Client.Photon.Hashtable changedProps)
        {
            InvokeCallbacks(CallBackType.OnPlayerPropertiesUpdate);
            InvokeCallbacks(CallBackType.OnPlayerPropertiesUpdate, targetPlayer);
            InvokeCallbacks(CallBackType.OnPlayerPropertiesUpdate, changedProps);
            InvokeCallbacks(CallBackType.OnPlayerPropertiesUpdate, targetPlayer, changedProps);
            base.OnPlayerPropertiesUpdate(targetPlayer, changedProps);
        }

        public override void OnMasterClientSwitched(Player newMasterClient)
        {
            InvokeCallbacks(CallBackType.OnMasterClientSwitched);
            InvokeCallbacks(CallBackType.OnMasterClientSwitched, newMasterClient);
            base.OnMasterClientSwitched(newMasterClient);
        }

        public override void OnCreateRoomFailed(short returnCode, string message)
        {
            InvokeCallbacks(CallBackType.OnCreateRoomFailed);
            InvokeCallbacks(CallBackType.OnCreateRoomFailed, returnCode);
            InvokeCallbacks(CallBackType.OnCreateRoomFailed, message);
            InvokeCallbacks(CallBackType.OnCreateRoomFailed, returnCode, message);
            base.OnCreateRoomFailed(returnCode, message);
        }

        public override void OnJoinRoomFailed(short returnCode, string message)
        {
            InvokeCallbacks(CallBackType.OnJoinRoomFailed);
            InvokeCallbacks(CallBackType.OnJoinRoomFailed, returnCode);
            InvokeCallbacks(CallBackType.OnJoinRoomFailed, message);
            InvokeCallbacks(CallBackType.OnJoinRoomFailed, returnCode, message);
            base.OnJoinRoomFailed(returnCode, message);
        }

        public override void OnJoinRandomFailed(short returnCode, string message)
        {
            InvokeCallbacks(CallBackType.OnJoinRandomFailed);
            InvokeCallbacks(CallBackType.OnJoinRandomFailed, returnCode);
            InvokeCallbacks(CallBackType.OnJoinRandomFailed, message);
            InvokeCallbacks(CallBackType.OnJoinRandomFailed, returnCode, message);
            base.OnJoinRandomFailed(returnCode, message);
        }

        public override void OnDisconnected(DisconnectCause cause)
        {
            InvokeCallbacks(CallBackType.OnDisconnected);
            InvokeCallbacks(CallBackType.OnDisconnected, cause);
            base.OnDisconnected(cause);
        }

        public override void OnConnected()
        {
            InvokeCallbacks(CallBackType.OnConnected);
            base.OnConnected();
        }

        public override void OnConnectedToMaster()
        {
            InvokeCallbacks(CallBackType.OnConnectedToMaster);
            base.OnConnectedToMaster();
        }

        public override void OnCustomAuthenticationResponse(Dictionary<string, object> data)
        {
            InvokeCallbacks(CallBackType.OnCustomAuthenticationResponse);
            InvokeCallbacks(CallBackType.OnCustomAuthenticationResponse, data);
            base.OnCustomAuthenticationResponse(data);
        }

        public override void OnCustomAuthenticationFailed(string debugMessage)
        {
            InvokeCallbacks(CallBackType.OnCustomAuthenticationFailed);
            InvokeCallbacks(CallBackType.OnCustomAuthenticationFailed, debugMessage);
            base.OnCustomAuthenticationFailed(debugMessage);
        }

        public override void OnCreatedRoom()
        {
            InvokeCallbacks(CallBackType.OnCreatedRoom);
            base.OnCreatedRoom();
        }

        public override void OnLeftLobby()
        {
            InvokeCallbacks(CallBackType.OnLeftLobby);
            base.OnLeftLobby();
        }

        public override void OnJoinedLobby()
        {
            InvokeCallbacks(CallBackType.OnJoinedLobby);
            base.OnJoinedLobby();
        }
    }
}
