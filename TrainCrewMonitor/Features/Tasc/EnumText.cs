namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// 列挙型と文字列の変換クラス
    /// </summary>
    public static class EnumText
    {
        /// <summary>
        /// TASC 動作フェーズを表示用文字列に変換する
        /// </summary>
        /// <param name="self">変換元の値</param>
        /// <returns>表示用文字列</returns>
        public static string ToText(this TASCPhase self)
        {
            switch (self)
            {
                case TASCPhase.Release: return "解除";
                case TASCPhase.Standby: return "制御待機";
                case TASCPhase.StopControl: return "停車制御";
                case TASCPhase.StopControlReduction: return "停車制御(低減)";
                case TASCPhase.SpeedControl: return "速度制御";
                case TASCPhase.HoldingControl: return "抑速制御";
                case TASCPhase.Stopped: return "停車";
                default: return "";
            }
        }

        /// <summary>
        /// ATO 動作フェーズを表示用文字列に変換する
        /// </summary>
        /// <param name="self">変換元の値</param>
        /// <returns>表示用文字列</returns>
        public static string ToText(this ATOPhase self)
        {
            switch (self)
            {
                case ATOPhase.Release: return "解除";
                case ATOPhase.Standby: return "制御待機";
                case ATOPhase.Acceleration: return "加速制御";
                case ATOPhase.StationStop: return "駅停車";
                case ATOPhase.OutsideStop: return "機外停車";
                case ATOPhase.ResponseWait: return "応答待機";
                default: return "";
            }
        }

        /// <summary>
        /// Xmlの文字列を列車の上下方向に変換する
        /// </summary>
        /// <param name="text">上り, 下り</param>
        /// <returns>列車の上下方向 (変換できない場合はUnknown)</returns>
        public static TrainDirection ToDirection(string text)
        {
            switch (text)
            {
                case "上り": return TrainDirection.Up;
                case "下り": return TrainDirection.Down;
                default: return TrainDirection.Unknown;
            }
        }

        /// <summary>
        /// Xmlの文字列をTASC 追加操作に変換する
        /// </summary>
        /// <param name="text">抑速</param>
        /// <returns>TASC 追加操作 (変換できない場合はNone)</returns>
        public static TASCOperation ToOperation(string text)
        {
            switch (text)
            {
                case "抑速": return TASCOperation.HoldingBrake;
                default: return TASCOperation.None;
            }
        }
    }
}
