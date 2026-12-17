using System.Collections.Generic;

namespace StatuteCity.Core
{
    /// <summary>Why a statute lost its effect.</summary>
    public static class InvalidReasons
    {
        public const int None = 0;
        /// <summary>Sunset: ExpiresTurn reached.</summary>
        public const int Expired = 1;
        /// <summary>Hierarchy: overridden by a higher (or earlier same-level) statute on the same axis.</summary>
        public const int Preempted = 2;
    }

    /// <summary>One statute (spec 2). Fields after ExpiresTurn are additions needed for hashing and hierarchy.</summary>
    public sealed class Statute
    {
        public string Id;            // "s{turn}-{index}", index is 1-based within the turn
        public string RawText;       // NFKC-normalized original text (tags included)
        public int? SunsetTurns;     // null = no sunset
        public int Hierarchy;        // 1..3
        public int Ambiguity;        // 0..1000
        public bool IsValid;
        public int CreatedTurn;
        public int ExpiresTurn;      // int.MaxValue when no sunset

        // Additions (not in spec 2 type table, needed by spec 5/6/9):
        public int Axis;             // -1 when the dictionary did not match
        public int Delta;            // raw dictionary delta (before clipping); 0 when unmatched
        public string Keyword;       // matched keyword, or null
        public int InvalidReason;    // InvalidReasons.*
        public int InvalidatedTurn;  // turn when it became invalid, 0 while valid

        public Statute Clone()
        {
            return (Statute)MemberwiseClone();
        }
    }

    /// <summary>Structured rule produced from one statute (spec 5).</summary>
    public sealed class Rule
    {
        public int Axis;
        public int Delta;
        public string SourceStatuteId;
    }

    public sealed class ZoneState
    {
        public int ZoneId;
        public string Role;
        public long Indicator;
        public int Strictness;       // interpretation strictness indicator (W2 spec 3.1), 0..StrictnessMax

        public ZoneState Clone()
        {
            return (ZoneState)MemberwiseClone();
        }
    }

    public sealed class GameState
    {
        public int Seed;
        public int Turn;
        public int[] W;
        public List<Statute> Statutes;
        public ZoneState[] Zones;
        public bool RunEnded;
        public int? EndingId;
        public int LoopholeCount;

        public int ValidStatuteCount()
        {
            int n = 0;
            for (int i = 0; i < Statutes.Count; i++)
            {
                if (Statutes[i].IsValid) n++;
            }
            return n;
        }

        public GameState Clone()
        {
            var c = (GameState)MemberwiseClone();
            c.W = (int[])W.Clone();
            c.Statutes = new List<Statute>(Statutes.Count);
            for (int i = 0; i < Statutes.Count; i++) c.Statutes.Add(Statutes[i].Clone());
            c.Zones = new ZoneState[Zones.Length];
            for (int i = 0; i < Zones.Length; i++) c.Zones[i] = Zones[i].Clone();
            return c;
        }
    }

    /// <summary>A loophole (event distortion) firing recorded in a turn report.</summary>
    public sealed class LoopholeEvent
    {
        public int Ordinal;          // 1-based firing count after this event
        public int ValidCount;
        public int Excess;           // ValidCount - LAW_LIMIT
        public int RepresentativeAxis;
        public int Rate;             // applied change rate (fixed-point, <= 0)
    }

    /// <summary>What happened in one turn. Not part of the hashed state.</summary>
    public sealed class TurnReport
    {
        public int Turn;
        public List<Rule> Rules = new List<Rule>();
        public int[] DeltaAxis;
        public List<LoopholeEvent> Loopholes = new List<LoopholeEvent>();
        public bool RunEnded;
        public int? EndingId;
        public int StrictnessDelta;          // rule distortion applied to every zone this turn (0 when it did not move)
        public int[] MapRates;               // per zone
        public int[] EconomicRates;          // per zone
    }
}
