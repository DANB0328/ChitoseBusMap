using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ChitoseGame
{
    public enum TrainType { Local, Rapid, Express }

    /// <summary>Tools/build_town_paths.py が作る、乗り物の通り道と電車の時刻。</summary>
    [Serializable]
    public sealed class TownPaths
    {
        public BusLine[] buses;
        public TaxiRoad[] taxis;
        public RailLine[] rails;
        public Train[] trains;

        public static TownPaths Load() => JsonUtility.FromJson<TownPaths>(Resources.Load<TextAsset>("TownPaths").text);

        /// <summary>エリアのバスが走る一周。lines はその中に入っている系統の数、stops は停留所までの距離。</summary>
        [Serializable] public sealed class BusLine { public string areaId; public int lines; public float[] points, stops; public string[] names; [NonSerialized] Polyline path; public Polyline Path => path ?? (path = new Polyline(points)); }
        [Serializable] public sealed class TaxiRoad { public string from, to; public float[] points; [NonSerialized] Polyline path; public Polyline Path => path ?? (path = new Polyline(points)); }
        /// <summary>北の端（札幌側）から始まる線。stations は長都・千歳・南千歳・新千歳空港の順の距離。</summary>
        [Serializable] public sealed class RailLine { public string id; public float[] points, stations; [NonSerialized] Polyline path; public Polyline Path => path ?? (path = new Polyline(points)); }

        [Serializable]
        public sealed class Train
        {
            const float Speed = 12, Stop = .5f; // 1分に1.2km、駅に30秒
            public string type, line;
            public bool toSapporo;
            public int[] stations, minutes;
            [Tooltip("駅を出るときの混みぐあい（1〜5）。時刻のCSVの値")] public int[] crowding;

            /// <summary>その時刻の混みぐあい。次の駅に着くまでは、前の駅を出たときの値。</summary>
            public int Crowding(float minute)
            {
                int i = 0;
                while (i + 1 < minutes.Length && minute >= minutes[i + 1]) i++;
                return Mathf.Clamp(crowding[i], 1, 5);
            }

            public TrainType Type => type == "local" ? TrainType.Local : type == "express" ? TrainType.Express : TrainType.Rapid;

            /// <summary>その時刻の線路上の距離。地図の外にいれば false。</summary>
            public bool Position(RailLine rail, float minute, out float distance)
            {
                float first = rail.stations[stations[0]], last = rail.stations[stations[stations.Length - 1]];
                int end = minutes[minutes.Length - 1], way = toSapporo ? -1 : 1;
                distance = 0;
                if (minute < minutes[0])
                {
                    distance = first - way * (minutes[0] - minute) * Speed;
                    return minute >= minutes[0] - 15 && Starts(rail, first) && Inside(rail, distance);
                }
                if (minute >= end)
                {
                    distance = last + way * Mathf.Max(0, minute - end - Stop) * Speed;
                    return minute < end + 15 && (minute <= end + Stop || Inside(rail, distance));
                }
                int i = 0;
                while (minute >= minutes[i + 1]) i++;
                float t = Mathf.InverseLerp(minutes[i] + Stop, minutes[i + 1], minute);
                distance = Mathf.Lerp(rail.stations[stations[i]], rail.stations[stations[i + 1]], Mathf.SmoothStep(0, 1, t));
                return true;
            }

            // 空港は線路の終わりなので、始発の電車は駅から現れる。
            bool Starts(RailLine rail, float first) => !(toSapporo && first >= rail.Path.Length - .01f);
            static bool Inside(RailLine rail, float d) => d >= 0 && d <= rail.Path.Length;
        }

        public RailLine Rail(string id) => rails.First(r => r.id == id);
    }

    /// <summary>折れ線の上の位置を、始点からの距離で求める。</summary>
    public sealed class Polyline
    {
        readonly Vector2[] points;
        readonly float[] at;
        public float Length => at[at.Length - 1];

        public Polyline(float[] flat)
        {
            points = new Vector2[flat.Length / 2];
            at = new float[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector2(flat[i * 2], flat[i * 2 + 1]);
                if (i > 0) at[i] = at[i - 1] + Vector2.Distance(points[i - 1], points[i]);
            }
        }

        public Vector2 Position(float distance)
        {
            int i = Array.BinarySearch(at, distance);
            if (i >= 0) return points[i];
            i = ~i;
            return i <= 0 ? points[0] : i >= at.Length ? points[at.Length - 1] : Vector2.Lerp(points[i - 1], points[i], (distance - at[i - 1]) / (at[i] - at[i - 1]));
        }
    }
}
