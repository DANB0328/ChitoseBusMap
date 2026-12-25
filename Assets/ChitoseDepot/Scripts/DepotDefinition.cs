using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChitoseDepot
{
    [CreateAssetMenu(menuName="Chitose/Depot Definition")]
    public sealed class DepotDefinition : ScriptableObject
    {
        public string depotId="chitose-main",displayName="千歳中央営業所",sceneName="Depot";
        [Tooltip("市街地上の架空の仮位置。実在の営業所を示しません")]
        public double latitude=42.824,longitude=141.649;
        public List<DepotParcel> parcels=new List<DepotParcel>();
        public List<FacilityPlacement> facilities=new List<FacilityPlacement>();
        public List<ParkingPlacement> parking=new List<ParkingPlacement>();
        public List<DepotLabel> labels=new List<DepotLabel>();
    }
    [Serializable]public sealed class DepotParcel {public string parcelId;public Rect localBounds;public bool initiallyUnlocked;public long futurePriceYen;}
    [Serializable]public sealed class FacilityPlacement {public string facilityId;public GameObject prefab;public Vector2 localPosition;}
    [Serializable]public sealed class ParkingPlacement {public string slotId;public Vector2 localPosition;public float heading;}
    [Serializable]public sealed class DepotLabel {public string text;public Vector2 position;}
}
