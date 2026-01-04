using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Objects
{
    [Unused]
    public class Citizen : GNPC
    {
        public override string NpcClass => "Citizen";

        public override string GetCurrentState()
        {
            throw new NotImplementedException();
        }

        protected override void HandleStateChange()
        {
            throw new NotImplementedException();
        }

        protected override void OnDie()
        {
            throw new NotImplementedException();
        }

        protected override void Think()
        {
            throw new NotImplementedException();
        }

        public override void HandleForceChangeState(string state)
        {
            throw new NotImplementedException();
        }
    }
}