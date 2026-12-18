using System.Collections.Generic;
using StatuteCity.Core;

namespace StatuteCity.Bridge
{
    /// <summary>Medieval counterpart of BridgeSession. It holds one MedievalEngine/State and is driven through the dispatcher.</summary>
    public sealed class MedievalBridgeSession
    {
        private readonly MedievalEngine _engine;

        public MedievalState State { get; private set; }
        public MedievalTurnReport LastReport { get; private set; }
        public int Revision { get; private set; }
        public MedievalCoreData Data { get; }

        public MedievalBridgeSession(MedievalEngine engine, int initialSeed, MedievalCoreData data = null)
        {
            _engine = engine;
            Data = data;
            var r = _engine.Reset(initialSeed);
            if (!r.IsOk) throw new System.InvalidOperationException("medieval reset failed: " + r.Error);
            State = r.Value;
        }

        public MedievalEngine Engine { get { return _engine; } }

        public Result<MedievalState> Reset(int seed)
        {
            var r = _engine.Reset(seed);
            if (r.IsOk)
            {
                State = r.Value;
                LastReport = null;
                Revision++;
            }
            return r;
        }

        public Result<MedievalTurnReport> SubmitTurn(IReadOnlyList<string> statutes)
        {
            var r = _engine.SubmitTurn(State, statutes);
            if (r.IsOk)
            {
                LastReport = r.Value;
                Revision++;
            }
            return r;
        }

        /// <summary>Restores a complete canonical medieval state. Ruleset/version mismatches are rejected by the serializer.</summary>
        public Result<MedievalState> Restore(string stateJson)
        {
            var r = MedievalStateSerializer.FromJson(stateJson);
            if (r.IsOk)
            {
                State = r.Value;
                LastReport = null;
                Revision++;
            }
            return r;
        }
    }
}
