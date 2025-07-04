using GPhys.Types.Abstracts;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.GameModes
{
    public class Lava : CGPhysGameMode
    {
        public AudioSource lavaMusic;

        public Lava() : base("Lava")
        {
        }
        public override void OnGameStart()
        {
            base.OnGameStart();
        }
        public override void OnGameEnd()
        {
            base.OnGameEnd();
        }
        public override void GameUpdate()
        {
            base.GameUpdate();
        }
    }
}
