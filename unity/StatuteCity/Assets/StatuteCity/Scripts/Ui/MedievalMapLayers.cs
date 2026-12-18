using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using StatuteCity.Core;

namespace StatuteCity.Game.Ui
{
    public enum MedievalMapLayer
    {
        Normal = 0,
        Roads = 1,
        Water = 2,
        LandValue = 3,
        Risk = 4,
    }

    /// <summary>Public district view model of the medieval map. Only allowlisted, already confirmed fields are copied.</summary>
    public sealed class MedievalDistrictSnapshot
    {
        public string Id;
        public string Name;
        public int LandValue;
        public bool RoadConnected;
        public int RoadDistance;
        public int RoadCapacity;
        public int WaterSupply;
        public int WaterDemand;
        public int WaterShortage;
        public int WaterPollution;
        public int WaterQuality;
    }

    /// <summary>Public parcel view model: logical IDs and logical coordinates only.</summary>
    public sealed class MedievalParcelSnapshot
    {
        public string Id;
        public string DistrictId;
        public int Col;
        public int Row;
        public string BuildingId;
    }

    /// <summary>
    /// Public building view model. Raw Condition is never copied: ObservedCondition is present only when a confirmed
    /// inspection exists (InspectedTurn within the processed turn); otherwise it is null and hidden deterioration cannot leak.
    /// </summary>
    public sealed class MedievalBuildingSnapshot
    {
        public string Id;
        public string DistrictId;
        public string ParcelId;
        public string Type;
        public string Material;
        public string Use;
        public bool Inspected;
        public int? ObservedCondition;
    }

    public sealed class MedievalRoadSnapshot
    {
        public string Id;
        public string From;
        public string To;
        public bool IsBridge;
        public bool BridgeIntact;
        public bool Blocked;
    }

    public sealed class MedievalWaterNodeSnapshot
    {
        public string Id;
        public string DistrictId;
        public string Kind;
        public int Supply;
        public int WaterAmount;
        public int Pollution;
        public int Quality;
    }

    /// <summary>Confirmed disaster history. Internal Risk and Roll are deliberately absent.</summary>
    public sealed class MedievalDisasterEventSnapshot
    {
        public int Turn;
        public string Kind;
        public string DistrictId;
        public string BuildingId;
        public int Damage;
        public bool Destroyed;
    }

    public sealed class MedievalRepairEventSnapshot
    {
        public int Turn;
        public string BuildingId;
        public string DistrictId;
        public int Cost;
        public int RestoredTo;
    }

    /// <summary>
    /// Public map snapshot: the only entry point that accepts a raw MedievalState. Mesh builders, camera, layers and labels
    /// consume this view model and never the core state. W, statutes, causality, treasury, seed, PRNG state, future events,
    /// internal Risk/Roll and uninspected Condition are excluded by construction.
    /// </summary>
    public sealed class MedievalMapSnapshot
    {
        public int Turn;
        public bool RunEnded;
        public List<MedievalDistrictSnapshot> Districts = new List<MedievalDistrictSnapshot>();
        public List<MedievalParcelSnapshot> Parcels = new List<MedievalParcelSnapshot>();
        public List<MedievalBuildingSnapshot> Buildings = new List<MedievalBuildingSnapshot>();
        public List<MedievalRoadSnapshot> Roads = new List<MedievalRoadSnapshot>();
        public List<MedievalWaterNodeSnapshot> WaterNodes = new List<MedievalWaterNodeSnapshot>();
        public List<MedievalDisasterEventSnapshot> Disasters = new List<MedievalDisasterEventSnapshot>();
        public List<MedievalRepairEventSnapshot> Repairs = new List<MedievalRepairEventSnapshot>();
    }

    public sealed class MedievalOverlayMarker
    {
        public string Kind;
        public string Id;
        public string DistrictId;
        public string SubKind;
        public string Shape;
        public int Value;
        public string LabelKey;
    }

    public sealed class MedievalMapOverlay
    {
        public MedievalMapLayer Layer;
        public List<MedievalOverlayMarker> Markers = new List<MedievalOverlayMarker>();
        public string LegendKey;
    }

    public static class MedievalMapLayers
    {
        public static readonly string[] ApprovedLayerNames = { "normal", "roads", "water", "landvalue", "risk" };

        /// <summary>Builds the allowlisted public snapshot from the raw core state.</summary>
        public static MedievalMapSnapshot CaptureSnapshot(MedievalState state)
        {
            if (state == null) return new MedievalMapSnapshot();
            var snapshot = new MedievalMapSnapshot { Turn = state.Turn, RunEnded = state.RunEnded };
            for (int i = 0; i < state.Districts.Count; i++)
            {
                MedievalDistrict d = state.Districts[i];
                if (d == null) continue;
                MedievalDistrictNetworkState n = state.Network == null ? null : state.Network.Find(d.Id);
                snapshot.Districts.Add(new MedievalDistrictSnapshot
                {
                    Id = d.Id,
                    Name = d.Name,
                    LandValue = d.LandValue,
                    RoadConnected = n != null && n.RoadConnected,
                    RoadDistance = n != null ? n.RoadDistance : 0,
                    RoadCapacity = n != null ? n.RoadCapacity : 0,
                    WaterSupply = n != null ? n.WaterSupply : 0,
                    WaterDemand = n != null ? n.WaterDemand : 0,
                    WaterShortage = n != null ? n.WaterShortage : 0,
                    WaterPollution = n != null ? n.WaterPollution : 0,
                    WaterQuality = n != null ? n.WaterQuality : 0,
                });
            }
            snapshot.Districts.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            for (int i = 0; i < state.Parcels.Count; i++)
            {
                MedievalParcel p = state.Parcels[i];
                if (p == null) continue;
                snapshot.Parcels.Add(new MedievalParcelSnapshot
                {
                    Id = p.Id,
                    DistrictId = p.DistrictId,
                    Col = p.Col,
                    Row = p.Row,
                    BuildingId = p.BuildingId ?? "",
                });
            }
            snapshot.Parcels.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            for (int i = 0; i < state.Buildings.Count; i++)
            {
                MedievalBuilding b = state.Buildings[i];
                if (b == null) continue;
                bool inspected = b.InspectedTurn > 0 && b.InspectedTurn <= state.Turn;
                snapshot.Buildings.Add(new MedievalBuildingSnapshot
                {
                    Id = b.Id,
                    DistrictId = b.DistrictId,
                    ParcelId = b.ParcelId,
                    Type = b.Type,
                    Material = b.Material,
                    Use = b.Use,
                    Inspected = inspected,
                    ObservedCondition = inspected ? (int?)b.Condition : null,
                });
            }
            snapshot.Buildings.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            for (int i = 0; i < state.Roads.Count; i++)
            {
                MedievalRoadEdge r = state.Roads[i];
                if (r == null) continue;
                snapshot.Roads.Add(new MedievalRoadSnapshot
                {
                    Id = r.Id,
                    From = r.From,
                    To = r.To,
                    IsBridge = r.IsBridge,
                    BridgeIntact = r.BridgeIntact,
                    Blocked = r.Blocked,
                });
            }
            snapshot.Roads.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            for (int i = 0; i < state.WaterNodes.Count; i++)
            {
                MedievalWaterNode w = state.WaterNodes[i];
                if (w == null) continue;
                snapshot.WaterNodes.Add(new MedievalWaterNodeSnapshot
                {
                    Id = w.Id,
                    DistrictId = w.DistrictId,
                    Kind = w.Kind,
                    Supply = w.Supply,
                    WaterAmount = w.WaterAmount,
                    Pollution = w.Pollution,
                    Quality = w.Quality,
                });
            }
            snapshot.WaterNodes.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));

            // Only confirmed histories up to the processed turn are public. Future records are not shown.
            for (int i = 0; i < state.Disasters.Count; i++)
            {
                MedievalDisasterRecord d = state.Disasters[i];
                if (d == null || d.Turn < 1 || d.Turn > state.Turn) continue;
                snapshot.Disasters.Add(new MedievalDisasterEventSnapshot
                {
                    Turn = d.Turn,
                    Kind = d.Kind,
                    DistrictId = d.DistrictId,
                    BuildingId = d.BuildingId,
                    Damage = d.Damage,
                    Destroyed = d.Destroyed,
                });
            }
            snapshot.Disasters.Sort((a, b) =>
            {
                int c = a.Turn.CompareTo(b.Turn);
                if (c != 0) return c;
                c = string.CompareOrdinal(a.Kind, b.Kind);
                if (c != 0) return c;
                c = string.CompareOrdinal(a.DistrictId, b.DistrictId);
                if (c != 0) return c;
                c = string.CompareOrdinal(a.BuildingId, b.BuildingId);
                if (c != 0) return c;
                c = a.Damage.CompareTo(b.Damage);
                if (c != 0) return c;
                return a.Destroyed.CompareTo(b.Destroyed);
            });

            for (int i = 0; i < state.Repairs.Count; i++)
            {
                MedievalRepairRecord r = state.Repairs[i];
                if (r == null || r.Turn < 1 || r.Turn > state.Turn) continue;
                snapshot.Repairs.Add(new MedievalRepairEventSnapshot
                {
                    Turn = r.Turn,
                    BuildingId = r.BuildingId,
                    DistrictId = r.DistrictId,
                    Cost = r.Cost,
                    RestoredTo = r.RestoredTo,
                });
            }
            snapshot.Repairs.Sort((a, b) =>
            {
                int c = a.Turn.CompareTo(b.Turn);
                if (c != 0) return c;
                c = string.CompareOrdinal(a.BuildingId, b.BuildingId);
                if (c != 0) return c;
                c = string.CompareOrdinal(a.DistrictId, b.DistrictId);
                if (c != 0) return c;
                c = a.Cost.CompareTo(b.Cost);
                if (c != 0) return c;
                return a.RestoredTo.CompareTo(b.RestoredTo);
            });
            return snapshot;
        }

        /// <summary>Deterministic text of every public field (for non-interference checks). Contains no hidden values.</summary>
        public static string DescribeSnapshot(MedievalMapSnapshot s)
        {
            if (s == null) return "";
            var sb = new StringBuilder();
            sb.Append("T=").Append(s.Turn.ToString(CultureInfo.InvariantCulture))
              .Append(";E=").Append(s.RunEnded ? "1" : "0").Append('\n');
            for (int i = 0; i < s.Districts.Count; i++)
            {
                MedievalDistrictSnapshot d = s.Districts[i];
                sb.Append("D|").Append(d.Id).Append('|').Append(d.Name).Append('|').Append(d.LandValue.ToString(CultureInfo.InvariantCulture))
                  .Append('|').Append(d.RoadConnected ? "1" : "0").Append('|').Append(d.RoadDistance.ToString(CultureInfo.InvariantCulture))
                  .Append('|').Append(d.RoadCapacity.ToString(CultureInfo.InvariantCulture)).Append('|').Append(d.WaterSupply.ToString(CultureInfo.InvariantCulture))
                  .Append('|').Append(d.WaterDemand.ToString(CultureInfo.InvariantCulture)).Append('|').Append(d.WaterShortage.ToString(CultureInfo.InvariantCulture))
                  .Append('|').Append(d.WaterPollution.ToString(CultureInfo.InvariantCulture)).Append('|').Append(d.WaterQuality.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            for (int i = 0; i < s.Parcels.Count; i++)
            {
                MedievalParcelSnapshot p = s.Parcels[i];
                sb.Append("P|").Append(p.Id).Append('|').Append(p.DistrictId).Append('|').Append(p.Col.ToString(CultureInfo.InvariantCulture))
                  .Append('|').Append(p.Row.ToString(CultureInfo.InvariantCulture)).Append('|').Append(p.BuildingId).Append('\n');
            }
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                MedievalBuildingSnapshot b = s.Buildings[i];
                sb.Append("B|").Append(b.Id).Append('|').Append(b.DistrictId).Append('|').Append(b.ParcelId).Append('|').Append(b.Type)
                  .Append('|').Append(b.Material).Append('|').Append(b.Use).Append('|').Append(b.Inspected ? "1" : "0").Append('|');
                if (b.ObservedCondition.HasValue) sb.Append(b.ObservedCondition.Value.ToString(CultureInfo.InvariantCulture)); else sb.Append("-");
                sb.Append('\n');
            }
            for (int i = 0; i < s.Roads.Count; i++)
            {
                MedievalRoadSnapshot r = s.Roads[i];
                sb.Append("R|").Append(r.Id).Append('|').Append(r.From).Append('|').Append(r.To).Append('|').Append(r.IsBridge ? "1" : "0")
                  .Append('|').Append(r.BridgeIntact ? "1" : "0").Append('|').Append(r.Blocked ? "1" : "0").Append('\n');
            }
            for (int i = 0; i < s.WaterNodes.Count; i++)
            {
                MedievalWaterNodeSnapshot w = s.WaterNodes[i];
                sb.Append("W|").Append(w.Id).Append('|').Append(w.DistrictId).Append('|').Append(w.Kind).Append('|')
                  .Append(w.Supply.ToString(CultureInfo.InvariantCulture)).Append('|').Append(w.WaterAmount.ToString(CultureInfo.InvariantCulture))
                  .Append('|').Append(w.Pollution.ToString(CultureInfo.InvariantCulture)).Append('|').Append(w.Quality.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            for (int i = 0; i < s.Disasters.Count; i++)
            {
                MedievalDisasterEventSnapshot d = s.Disasters[i];
                sb.Append("X|").Append(d.Turn.ToString(CultureInfo.InvariantCulture)).Append('|').Append(d.Kind).Append('|').Append(d.DistrictId)
                  .Append('|').Append(d.BuildingId).Append('|').Append(d.Damage.ToString(CultureInfo.InvariantCulture)).Append('|').Append(d.Destroyed ? "1" : "0").Append('\n');
            }
            for (int i = 0; i < s.Repairs.Count; i++)
            {
                MedievalRepairEventSnapshot r = s.Repairs[i];
                sb.Append("F|").Append(r.Turn.ToString(CultureInfo.InvariantCulture)).Append('|').Append(r.BuildingId).Append('|').Append(r.DistrictId)
                  .Append('|').Append(r.Cost.ToString(CultureInfo.InvariantCulture)).Append('|').Append(r.RestoredTo.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Builds the information markers and legend key for one layer (stub until task B4).</summary>
        public static MedievalMapOverlay BuildOverlay(MedievalMapSnapshot snapshot, MedievalMapLayer layer)
        {
            return new MedievalMapOverlay { Layer = layer };
        }

        public static string LayerNameKey(MedievalMapLayer layer)
        {
            switch (layer)
            {
                case MedievalMapLayer.Roads: return "medieval.layer.roads";
                case MedievalMapLayer.Water: return "medieval.layer.water";
                case MedievalMapLayer.LandValue: return "medieval.layer.landvalue";
                case MedievalMapLayer.Risk: return "medieval.layer.risk";
                default: return "medieval.layer.normal";
            }
        }
    }
}
