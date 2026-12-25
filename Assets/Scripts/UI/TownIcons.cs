using UnityEngine;

namespace ChitoseGame.UI
{
    /// <summary>
    /// 地図で使うアイコンの置き場所。Assets/Data/TownIcons.asset をInspectorで開き、画像を入れる。
    /// 空のところは、無地の丸や「3/5」の文字で表示する。
    /// </summary>
    [CreateAssetMenu(menuName = "Chitose Game/地図のアイコン")]
    public sealed class TownIcons : ScriptableObject
    {
        [Header("バス（何種類でもよい。順番に使う）")]
        public Texture2D[] buses = new Texture2D[0];

        [Header("電車")]
        [Tooltip("各駅停車")] public Texture2D trainLocal;
        [Tooltip("快速エアポート（区間快速・特別快速もここ）")] public Texture2D trainRapid;
        [Tooltip("特急（今の時刻のCSVには1本もない）")] public Texture2D trainExpress;

        [Header("タクシー")]
        [Tooltip("乗客が乗っていない")] public Texture2D taxiEmpty;
        [Tooltip("乗客が乗っている")] public Texture2D taxiOccupied;

        [Header("混みぐあい（1＝座席に座れる 〜 5＝かなり混み合う）")]
        [Tooltip("人が5人並んだ画像を、すいている順に5枚")] public Texture2D[] crowding = new Texture2D[5];

        [Header("大きさ（画面のピクセル。高さは画像の比率で決まる）")]
        public float busWidth = 34, trainWidth = 40, taxiWidth = 24, crowdingWidth = 58;

        public Texture2D Bus(int index) => buses.Length == 0 ? null : buses[index % buses.Length];
        public Texture2D Train(TrainType type) => type == TrainType.Local ? trainLocal : type == TrainType.Rapid ? trainRapid : trainExpress;
        public Texture2D Taxi(bool occupied) => occupied ? taxiOccupied : taxiEmpty;
        public Texture2D Crowding(int level) => level >= 1 && level <= crowding.Length ? crowding[level - 1] : null;
    }
}
