using System.Collections.Generic;
using StatuteCity.Core;

namespace StatuteCity.Bridge
{
    /// <summary>
    /// The game session the bridge drives: one Engine and one GameState. Not thread-safe;
    /// every call must go through the IBridgeDispatcher. The game view reads the same object on the game thread.
    /// </summary>
    public sealed class BridgeSession
    {
        private readonly Engine _engine;

        public GameState State { get; private set; }

        /// <summary>Report of the last accepted /law (the interpretation result). Null after /reset.</summary>
        public TurnReport LastReport { get; private set; }

        /// <summary>Increments on every state change so views can redraw only when needed.</summary>
        public int Revision { get; private set; }

        public BridgeSession(Engine engine, int initialSeed)
        {
            _engine = engine;
            State = engine.Reset(initialSeed);
        }

        public Engine Engine
        {
            get { return _engine; }
        }

        public void Reset(int seed)
        {
            State = _engine.Reset(seed);
            LastReport = null;
            Revision++;
        }

        public Result<TurnReport> SubmitTurn(IReadOnlyList<string> statutes)
        {
            var r = _engine.SubmitTurn(State, statutes);
            if (r.IsOk)
            {
                LastReport = r.Value;
                Revision++;
            }
            return r;
        }

        /// <summary>Restores a snapshot (canonical state JSON). Used by save/load in the game.</summary>
        public Result<GameState> Restore(string stateJson)
        {
            var r = StateSerializer.FromJson(stateJson);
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
