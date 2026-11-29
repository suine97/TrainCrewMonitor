using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using TrainCrew;
using TrainCrewMonitor.Common;

namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// TASC演算クラス
    /// </summary>
    public sealed class TASCCalculator
    {
        /// <summary>
        /// TASC 停車パターン用減速度
        /// </summary>
        private readonly float stoppingDeceleration = 3.0f;

        /// <summary>
        /// TASC 軽減パターン用減速度
        /// </summary>
        private readonly float stoppingReductionDeceleration = 2.0f;

        /// <summary>
        /// TASC 速度制限パターン用減速度
        /// </summary>
        private readonly float limitSpeedDeceleration = 2.5f;

        /// <summary>
        /// TASC 停車パターン
        /// </summary>
        private float stoppingPattern = 0.0f;

        /// <summary>
        /// TASC 停車軽減パターン
        /// </summary>
        private float stoppingReductionPattern = 0.0f;

        /// <summary>
        /// TASC 停車パターン用オフセット距離
        /// </summary>
        private readonly float distanceOffset = 2.00f;

        /// <summary>
        /// TASC 一時保存用動作フェーズ
        /// </summary>
        private TASCPhase savedTASCPhase = TASCPhase.Release;

        /// <summary>
        /// TASC 一時保存用目標制限速度
        /// </summary>
        private float targetLimitSpeed = 0.0f;

        /// <summary>
        /// TASC 一時保存用目標制限距離
        /// </summary>
        private float targetLimitDistance = 0.0f;

        /// <summary>
        /// TASC 保持中の速度制限情報
        /// (次の制限速度が到達前により低い制限へ切り替わった場合に、手前の制限を保持する)
        /// </summary>
        private readonly List<HoldLimit> holdLimitList = new List<HoldLimit>();

        /// <summary>
        /// TASC 保持中の速度制限を通過後に解除するまでの距離[m]
        /// </summary>
        private readonly float holdLimitReleaseDistance = 30.0f;

        /// <summary>
        /// TASC 一時保存用次制限速度
        /// </summary>
        private float lastNextLimitSpeed = -1.0f;

        /// <summary>
        /// TASC 一時保存用次制限距離
        /// </summary>
        private float lastNextLimitDistance = 0.0f;

        /// <summary>
        /// TASC 一時保存用次駅名
        /// </summary>
        private string lastNextStaName = "";

        /// <summary>
        /// TASC 一時保存用次駅残り距離
        /// </summary>
        private float lastNextStaDistance = 0.0f;

        /// <summary>
        /// TASC 駅停車判定
        /// </summary>
        private bool isStoppedStation = false;

        /// <summary>
        /// TASC 有効判定
        /// </summary>
        public bool IsTASCEnable { get; set; } = true;

        /// <summary>
        /// TASC 速度制御有効判定
        /// </summary>
        public bool IsTASCSpeedControlEnable { get; set; } = true;

        /// <summary>
        /// TASC 動作開始判定
        /// </summary>
        public bool IsTASCOperation { get; private set; } = false;

        /// <summary>
        /// TASC ブレーキ動作判定
        /// </summary>
        public bool IsTASCBraking { get; private set; } = false;

        /// <summary>
        /// TASC 動作フェーズ
        /// [制御待機, 停車制御, 停車制御(低減), 速度制御, 抑速制御, 停車, 解除]
        /// </summary>
        public TASCPhase TASCPhase { get; private set; } = TASCPhase.Release;

        /// <summary>
        /// TASC パターンモード
        /// [平常, 高速, 低速]
        /// </summary>
        public TASCPatternMode TASCPatternMode { get; set; } = TASCPatternMode.Normal;

        /// <summary>
        /// TASC 追加操作
        /// </summary>
        private TASCOperation additionalOperation = TASCOperation.None;

        /// <summary>
        /// TASC 停車演算パターン(km/h)
        /// </summary>
        public float PatternSpeed { get; private set; } = 0.0f;

        /// <summary>
        /// TASC 速度制限演算パターン(km/h)
        /// </summary>
        public float LimitPatternSpeed { get; private set; } = 0.0f;

        /// <summary>
        /// TASC XML 制限速度(km/h)
        /// </summary>
        private float upcomingLimitSpeed = 0.0f;

        /// <summary>
        /// TASC XML 制限速度までの残り距離(m)
        /// </summary>
        private float upcomingLimitDistance = 0.0f;

        /// <summary>
        /// TASC 演算減速度(km/h/s)
        /// </summary>
        public float Deceleration { get; private set; } = 0.0f;

        /// <summary>
        /// TASC ハンドル段数
        /// </summary>
        public int TASCNotch { get; private set; } = 0;

        /// <summary>
        /// TASC SAP圧力値(kPa)
        /// </summary>
        public float SAPPressure { get; private set; } = 0.0f;

        /// <summary>
        /// TASC 平均勾配値(‰)
        /// </summary>
        public float GradientAverage { get; private set; } = 0.0f;

        /// <summary>
        /// TASC 制動待機距離[m]
        /// </summary>
        public float StandbyBrakingDistance { get; private set; } = 700.0f;

        /// <summary>
        /// ATO 有効判定
        /// </summary>
        public bool IsATOEnable { get; set; } = false;

        /// <summary>
        /// ATO 最高速度到達フラグ
        /// </summary>
        private bool isATOMaxSpeedReached = false;

        /// <summary>
        /// ATO 出発ボタン操作有効判定
        /// </summary>
        public bool IsATOStartButtonControl { get; set; } = false;

        /// <summary>
        /// ATO 出発ボタン押下判定
        /// </summary>
        public bool IsATOStartButtonActive { get; set; } = false;

        /// <summary>
        /// ATO 動作フェーズ
        /// [制御待機, 加速制御, 駅停車, 機外停車, 応答待機, 解除]
        /// </summary>
        public ATOPhase ATOPhase { get; private set; } = ATOPhase.Release;

        /// <summary>
        /// ATO パターンモード
        /// [平常, 回復, 遅速]
        /// </summary>
        public ATOPatternMode ATOPatternMode { get; set; } = ATOPatternMode.Normal;

        /// <summary>
        /// ATO 一時保存用動作フェーズ
        /// </summary>
        private ATOPhase? savedATOPhase = ATOPhase.Release;

        /// <summary>
        /// ATO 一時保存用最高速度
        /// </summary>
        private float lastATOMaxSpeed = 0.0f;

        /// <summary>
        /// ATO 発車中判定 (発車してから動き出すまで)
        /// </summary>
        private bool isATOStarting = false;

        /// <summary>
        /// ATO 発車中判定の上限時刻 (未設定はnull)
        /// </summary>
        private DateTime? atoStartDeadline = null;

        /// <summary>
        /// ATO 発車中判定の上限時間[s]
        /// </summary>
        private readonly float atoStartTimeout = 5.0f;

        /// <summary>
        /// ATO 一時保存用停車駅名
        /// </summary>
        private string atoStoppedStationName = "";

        /// <summary>
        /// ATO 動作フェーズ遅延遷移の予定時刻 (予約なしはnull)
        /// </summary>
        private DateTime? atoPhaseReturnTime = null;

        /// <summary>
        /// ATO ハンドル段数
        /// </summary>
        public int ATONotch { get; private set; } = 0;

        /// <summary>
        /// ATO 最高速度(km/h)
        /// </summary>
        private float atoMaxSpeed = 0.0f;

        /// <summary>
        /// ツーハンドル運転台判定
        /// </summary>
        public bool IsTwoHandle { get; private set; } = false;

        /// <summary>
        /// 電磁直通ブレーキ車判定
        /// </summary>
        public bool IsSMEEBrake { get; private set; } = false;

        /// <summary>
        /// SAP圧リセット判定
        /// </summary>
        private bool isSAPReset = false;

        /// <summary>
        /// 勾配起動スイッチ判定
        /// </summary>
        public bool IsGradientStart { get; private set; } = false;

        /// <summary>
        /// 列車の上下方向
        /// [上り, 下り, 判定不能]
        /// </summary>
        private TrainDirection trainDirection = TrainDirection.Unknown;

        /// <summary>
        /// 勾配係数
        /// </summary>
        private readonly int gradientCoefficient = 35;

        /// <summary>
        /// 停止位置範囲
        /// </summary>
        private readonly float stopRange = 3.00f;

        /// <summary>
        /// 停止位置オフセット距離
        /// </summary>
        private float stopPositionOffset = 0.0f;

        /// <summary>
        /// 車両性能
        /// </summary>
        private TrainSpec trainSpec = TrainSpec.Find(TrainModel.None);

        /// <summary>
        /// ブレーキ曲線データ管理
        /// </summary>
        private readonly BrakingCurveRepository brakingCurveRepository = new BrakingCurveRepository();

        /// <summary>
        /// 使用中のブレーキ曲線 (読み込めていない場合はnull)
        /// </summary>
        private BrakingCurveSet brakingCurve = null;

        /// <summary>
        /// 空気ブレーキのみのブレーキ曲線データ管理 (電磁直通ブレーキ車のレバーサ中立時用)
        /// </summary>
        private readonly BrakingCurveRepository airBrakingCurveRepository = new BrakingCurveRepository("Bin_Air");

        /// <summary>
        /// 使用中の空気ブレーキのみのブレーキ曲線 (読み込めていない、または電磁直通ブレーキ車以外はnull)
        /// </summary>
        private BrakingCurveSet airBrakingCurve = null;

        /// <summary>
        /// ブレーキ曲線の段数保持時間[s]
        /// (段数を変更した後は保持時間が経過するまで段数を変更しない)
        /// </summary>
        private readonly float brakingCurveNotchHoldTime = 0.5f;

        /// <summary>
        /// ブレーキ曲線の目標距離補正
        /// (補正[m] = 基本値 + Min(最大値, 残り距離×割合)。残り距離が最小距離以下、または目標の制限速度が制限速度以下の場合は補正しない)
        /// </summary>
        private readonly float brakingCurveOffsetBase = 0.13f;
        private readonly float brakingCurveOffsetRate = 0.04f;
        private readonly float brakingCurveOffsetMax = 2.0f;
        private readonly float brakingCurveOffsetMinDistance = 5.0f;
        private readonly float brakingCurveOffsetLimitSpeed = 12.0f;

        /// <summary>
        /// ブレーキ曲線の保持中の段数 (TrainSpec.ConstDeceleration の添字、0は未設定)
        /// </summary>
        private int brakingCurveNotch = 0;

        /// <summary>
        /// ブレーキ曲線の段数保持の終了時刻 (保持なしはnull)
        /// </summary>
        private DateTime? brakingCurveNotchHoldDeadline = null;

        /// <summary>
        /// ブレーキ曲線で判定した今回の出力段数 (ブレーキ曲線を使用しない場合は0)
        /// </summary>
        private int brakingCurveOutputNotch = 0;

        /// <summary>
        /// 停止直前判定 (一度停止直前判定に切り替えたら停車制御の終了まで継続する)
        /// (ブレーキ曲線使用時は、停車制御(低減)に移行したら必要減速度に最も近い段数で判定する。
        ///  段数を下げた後のブレーキの緩み遅れを毎周期の判定で補正し、停止位置の手前に停車するのを抑える)
        /// </summary>
        private bool isFinalApproach = false;

        /// <summary>
        /// レバーサ中立判定速度[km/h]
        /// (停車制御の開始時にこの速度未満ならレバーサを中立にし、空気ブレーキのみで停車する。
        ///  電磁直通ブレーキ車のみ)
        /// </summary>
        private readonly float reverserNeutralSpeed = 45.0f;

        /// <summary>
        /// レバーサ中立時の空走時間[s] (空気ブレーキのみ)
        /// </summary>
        private readonly float reverserNeutralFreeRunningTime = 0.4f;

        /// <summary>
        /// レバーサ中立有効判定
        /// (空気ブレーキのみのブレーキ曲線を読み込めている電磁直通ブレーキ車のみ有効。
        ///  電制ありのブレーキ曲線では空気ブレーキのみの制動力が不足し行き過ぎることを動作確認ログで確認済み)
        /// </summary>
        private bool IsReverserNeutralEnable
        {
            get { return IsSMEEBrake && airBrakingCurve != null; }
        }

        /// <summary>
        /// TASC 抑速段数 (抑速制御中の出力段数。抑速は負の値、出力しない場合は0)
        /// (ツーハンドル車はATOの力行ノッチを負の値にして抑速段を出力する)
        /// </summary>
        public int SuppressNotch { get; private set; } = 0;

        /// <summary>
        /// 抑速 併用するブレーキ段数 (電磁直通ブレーキ車は端数あり、ブレーキなしは0)
        /// </summary>
        private float suppressBrakeNotch = 0.0f;

        /// <summary>
        /// 抑速 目標速度[km/h] (速度制限パターン)
        /// </summary>
        private float suppressTargetSpeed = 0.0f;

        /// <summary>
        /// 抑速 段数保持時間[s] (段数を変更した後は保持時間が経過するまで段数を変更しない)
        /// </summary>
        private readonly float suppressNotchHoldTime = 1.0f;

        /// <summary>
        /// 抑速 段数保持の終了時刻 (保持なしはnull)
        /// </summary>
        private DateTime? suppressNotchHoldDeadline = null;

        /// <summary>
        /// 抑速 開始時に選択する段数の減速度の余裕[km/h/s]
        /// (勾配による加速度を上回り、かつ差がこの値未満の段数を選択する)
        /// </summary>
        private readonly float suppressStartMargin = 0.5f;

        /// <summary>
        /// 勾配加速度換算係数 (勾配[‰] / 係数 で勾配による加速度[km/h/s]に換算する)
        /// </summary>
        private readonly float gradientAccelerationCoefficient = 28.5f;

        /// <summary>
        /// 現在位置の勾配による加速度[km/h/s] (下り勾配が正)
        /// </summary>
        private float pitchAcceleration = 0.0f;

        /// <summary>
        /// 現在速度[km/h]
        /// </summary>
        private float currentSpeed = 0.0f;

        /// <summary>
        /// 編成両数
        /// </summary>
        private int carCount = 0;

        /// <summary>
        /// 現在加速度[km/h/s] (前回の演算からの速度変化)
        /// </summary>
        private float currentAcceleration = 0.0f;

        /// <summary>
        /// 加速度演算用 前回の演算時刻 (未演算はnull)
        /// </summary>
        private DateTime? lastUpdateTime = null;

        /// <summary>
        /// レバーサ中立判定 (TASCがレバーサを中立にしている)
        /// </summary>
        public bool IsReverserNeutral { get; private set; } = false;

        /// <summary>
        /// レバーサ中立確認判定 (中立指令後にレバーサが中立になったことを確認した)
        /// </summary>
        private bool isReverserNeutralConfirmed = false;

        /// <summary>
        /// 前回演算時の停車制御中判定 (停車制御の開始を判定するため)
        /// </summary>
        private bool wasStopControl = false;

        /// <summary>
        /// 前回演算時の速度制御中判定 (速度制御の開始を判定するため)
        /// </summary>
        private bool wasSpeedControl = false;

        /// <summary>
        /// 速度制御 保持中の段数 (段数別減速度情報で判定した段数、0は未設定)
        /// </summary>
        private int limitControlNotch = 0;

        /// <summary>
        /// 速度制御 段数保持時間[s] (段数を変更した後は保持時間が経過するまで段数を変更しない)
        /// </summary>
        private readonly float limitControlNotchHoldTime = 0.5f;

        /// <summary>
        /// 速度制御 段数保持の終了時刻 (保持なしはnull)
        /// </summary>
        private DateTime? limitControlNotchHoldDeadline = null;

        /// <summary>
        /// 速度制御 ブレーキ立ち上がり中に段数を下げない時間の空走時間に対する倍率
        /// (段数を上げてから空走時間×倍率が経過するまでは、ブレーキが立ち上がりきっていないため段数を下げない)
        /// </summary>
        private readonly float limitBrakeBuildUpRate = 2.0f;

        /// <summary>
        /// 速度制御 ブレーキ立ち上がり中の終了時刻 (未設定はnull)
        /// </summary>
        private DateTime? limitBrakeBuildUpDeadline = null;

        /// <summary>
        /// 速度制御 段数を下げる場合に必要な減速距離に加える余裕の割合
        /// (余裕なく段数を下げて直ちに上げ直す往復を防ぐ)
        /// </summary>
        private readonly float limitNotchDownMarginRate = 0.1f;

        /// <summary>
        /// 速度制御 空走時間の残り[s]
        /// (段数を上げた後、ブレーキが効き始めるまでの時間。必要な減速距離に空走距離として加える)
        /// </summary>
        private float limitFreeRunningRemain = 0.0f;

        /// <summary>
        /// 前回の演算からの経過時間[s]
        /// </summary>
        private float updateInterval = 0.0f;

        /// <summary>
        /// 速度制御 目標地点の手前の余裕距離[m]
        /// </summary>
        private readonly float limitControlMarginDistance = 5.0f;

        /// <summary>
        /// 速度制御 最も弱い段数でブレーキを緩める余裕距離[m]
        /// </summary>
        private readonly float limitControlReleaseDistance = 30.0f;

        /// <summary>
        /// 速度制御 レバーサ中立判定の目標速度との差[km/h]・速度[km/h]
        /// (速度制御の開始時に、中立判定速度未満、または目標速度との差と速度がこの値未満なら中立)
        /// </summary>
        private readonly float limitNeutralSpeedDifference = 10.0f;
        private readonly float limitNeutralSpeed = 55.0f;

        /// <summary>
        /// レバーサ出力指令 (1:前進, 0:中立、出力しない場合はnull。出力値取得時に消去)
        /// </summary>
        private int? reverserCommand = null;

        /// <summary>
        /// ブレーキ曲線の読み込み状況
        /// </summary>
        public string BrakingCurveStatus
        {
            get { return brakingCurveRepository.Status; }
        }

        /// <summary>
        /// 空気ブレーキのみのブレーキ曲線の読み込み状況
        /// </summary>
        public string AirBrakingCurveStatus
        {
            get { return airBrakingCurveRepository.Status; }
        }

        /// <summary>
        /// Xml 最高速度情報
        /// </summary>
        private List<MaxSpeedData> maxSpeedList;

        /// <summary>
        /// Xml 勾配情報
        /// </summary>
        private List<GradientData> gradientList;

        /// <summary>
        /// Xml 速度制限情報
        /// </summary>
        private List<SpeedLimitData> speedLimitList;

        /// <summary>
        /// Xml 追加操作情報
        /// </summary>
        private List<AdditionalOperationData> operationList;

        /// <summary>
        /// Xml 停止位置オフセット情報
        /// </summary>
        private List<StopPositionOffsetData> stopPositionOffsetList;

        /// <summary>
        /// Xml 抑速段減速度情報
        /// </summary>
        private DecelerationTable suppressDecelerationTable;

        /// <summary>
        /// Xml ブレーキ段数別減速度情報 (電制あり)
        /// </summary>
        private DecelerationTable brakeDecelerationTable;

        /// <summary>
        /// Xml ブレーキ段数別減速度情報 (空気ブレーキのみ)
        /// </summary>
        private DecelerationTable airBrakeDecelerationTable;

        /// <summary>
        /// Xml 読み込みに失敗したファイル名
        /// </summary>
        public List<string> XmlLoadErrorList { get; } = new List<string>();

        /// <summary>
        /// コンストラクタ
        /// </summary>
        public TASCCalculator()
        {
            // Xmlファイル読み込み
            gradientList = LoadXmlData(@"Xml\Gradient.xml", element => new GradientData
            {
                Direction = EnumText.ToDirection(element.Element("Direction").Value),
                StationName = element.Element("StationName").Value,
                Distance = float.Parse(element.Element("Distance").Value, CultureInfo.InvariantCulture),
                Gradient = float.Parse(element.Element("Gradient").Value, CultureInfo.InvariantCulture)
            });

            maxSpeedList = LoadXmlData(@"Xml\MaxSpeed.xml", element => new MaxSpeedData
            {
                Direction = EnumText.ToDirection(element.Element("Direction").Value),
                StationName = element.Element("StationName").Value,
                Class = element.Element("Class").Value,
                StartPos = float.Parse(element.Element("StartPos").Value, CultureInfo.InvariantCulture),
                EndPos = float.Parse(element.Element("EndPos").Value, CultureInfo.InvariantCulture),
                MaxSpeed = float.Parse(element.Element("MaxSpeed").Value, CultureInfo.InvariantCulture)
            });

            speedLimitList = LoadXmlData(@"Xml\SpeedLimit.xml", element => new SpeedLimitData
            {
                Direction = EnumText.ToDirection(element.Element("Direction").Value),
                StartPos = float.Parse(element.Element("StartPos").Value, CultureInfo.InvariantCulture),
                EndPos = float.Parse(element.Element("EndPos").Value, CultureInfo.InvariantCulture),
                Limit = float.Parse(element.Element("Limit").Value, CultureInfo.InvariantCulture),
                BackStopPosName = element.Element("BackStopPosName").Value,
                NextStopPosName = element.Element("NextStopPosName").Value
            });

            operationList = LoadXmlData(@"Xml\Operation.xml", element => new AdditionalOperationData
            {
                Direction = EnumText.ToDirection(element.Element("Direction").Value),
                StationName = element.Element("StationName").Value,
                StartPos = float.Parse(element.Element("StartPos").Value, CultureInfo.InvariantCulture),
                EndPos = float.Parse(element.Element("EndPos").Value, CultureInfo.InvariantCulture),
                AdditionalOperation = EnumText.ToOperation(element.Element("Operation").Value)
            });

            stopPositionOffsetList = LoadXmlData(@"Xml\StopPositionOffset.xml", element => new StopPositionOffsetData
            {
                Direction = EnumText.ToDirection(element.Element("Direction").Value),
                StationName = element.Element("StationName").Value,
                Offset = new List<float>
                {
                    float.Parse(element.Element("Offset1").Value, CultureInfo.InvariantCulture),
                    float.Parse(element.Element("Offset2").Value, CultureInfo.InvariantCulture),
                    float.Parse(element.Element("Offset3").Value, CultureInfo.InvariantCulture),
                    float.Parse(element.Element("Offset4").Value, CultureInfo.InvariantCulture),
                    float.Parse(element.Element("Offset5").Value, CultureInfo.InvariantCulture),
                    float.Parse(element.Element("Offset6").Value, CultureInfo.InvariantCulture)
                }
            });

            suppressDecelerationTable = LoadDecelerationTable(@"Xml\SuppressPattern.xml");
            brakeDecelerationTable = LoadDecelerationTable(@"Xml\BrakeDeceleration.xml");
            airBrakeDecelerationTable = LoadDecelerationTable(@"Xml\BrakeDeceleration_Air.xml");

            // 設定初期化
            IsATOEnable = false;
            IsTASCEnable = true;
            IsTASCSpeedControlEnable = true;
            IsATOStartButtonControl = false;
            IsATOStartButtonActive = false;

            // 変数初期化
            Reset();
        }

        /// <summary>
        /// TASC/ATO 状態初期化メソッド
        /// </summary>
        public void Reset()
        {
            // 勾配起動使用中なら解除
            ReleaseGradientStart();

            TASCPhase = TASCPhase.Stopped;
            savedTASCPhase = TASCPhase.Stopped;
            ATOPhase = ATOPhase.Release;
            savedATOPhase = ATOPhase.Release;
            additionalOperation = TASCOperation.None;
            trainDirection = TrainDirection.Unknown;
            ClearHoldLimit();
            atoStoppedStationName = "";
            atoPhaseReturnTime = null;
            EndATOStarting();
            ResetBrakingCurveNotch();
            IsReverserNeutral = false;
            isReverserNeutralConfirmed = false;
            reverserCommand = null;
            wasStopControl = false;
            wasSpeedControl = false;
            ResetLimitControlNotch();
            ResetSuppressNotch();
            IsTASCOperation = false;
            IsTASCBraking = false;
            isStoppedStation = true;
            isATOMaxSpeedReached = false;
            PatternSpeed = 120.0f;
            LimitPatternSpeed = 120.0f;
            Deceleration = 0.0f;
            upcomingLimitSpeed = 0.0f;
            upcomingLimitDistance = 0.0f;
            GradientAverage = 0.0f;
            stoppingPattern = 0.0f;
            stoppingReductionPattern = 0.0f;
            StandbyBrakingDistance = 700.0f;
            TASCNotch = 0;
            ATONotch = 0;
            atoMaxSpeed = 0.0f;
            lastATOMaxSpeed = 0.0f;
            SAPPressure = 0.0f;
            targetLimitSpeed = 0.0f;
            targetLimitDistance = 0.0f;
            stopPositionOffset = 0.0f;
            trainSpec = TrainSpec.Find(TrainModel.None);
            IsTwoHandle = trainSpec.IsTwoHandle;
            IsSMEEBrake = trainSpec.IsSMEEBrake;
            isSAPReset = false;
            brakingCurve = null;
            airBrakingCurve = null;
        }

        /// <summary>
        /// XmlData読み込みメソッド
        /// </summary>
        /// <typeparam name="T">データクラスの型</typeparam>
        /// <param name="filePath">ファイルパス</param>
        /// <param name="selector">Xml要素からデータへの変換処理</param>
        /// <param name="isEmbedded">実行ファイルに埋め込んだデータから読み込む場合はtrue</param>
        /// <returns>読み込んだデータのリスト (読み込み失敗時は空のリスト)</returns>
        private List<T> LoadXmlData<T>(string filePath, Func<XElement, T> selector, bool isEmbedded = false)
        {
            try
            {
                if (isEmbedded)
                {
                    // 実行ファイルに埋め込んだデータから読み込み (リソース名はファイルパスの区切りを'.'に置換したもの)
                    string resourceName = filePath.Replace('\\', '.');
                    using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                    {
                        if (stream == null) { throw new FileNotFoundException("埋め込みデータが見つかりません。", resourceName); }

                        return XElement.Load(stream).Elements().Select(selector).ToList();
                    }
                }

                // 実行ファイルのフォルダを基準に読み込み
                string fullPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, filePath);

                return XElement.Load(fullPath).Elements().Select(selector).ToList();
            }
            catch (Exception ex)
            {
                // 読み込み失敗時はログ出力し、ファイル名を記録
                Logger.Error($"Xmlファイル読み込みエラー ({filePath})", ex);
                XmlLoadErrorList.Add(filePath);

                return new List<T>();
            }
        }

        /// <summary>
        /// 段数別減速度情報読み込みメソッド (実行ファイルに埋め込んだデータから読み込む)
        /// </summary>
        /// <param name="filePath">ファイルパス</param>
        /// <returns>段数別減速度テーブル (読み込み失敗時は空のテーブル)</returns>
        private DecelerationTable LoadDecelerationTable(string filePath)
        {
            return new DecelerationTable(LoadXmlData(filePath, element => new DecelerationData
            {
                CarModel = element.Element("CarModel").Value,
                CarNum = int.Parse(element.Element("CarNum").Value, CultureInfo.InvariantCulture),
                Notch = int.Parse(element.Element("Notch").Value, CultureInfo.InvariantCulture),
                Speed = float.Parse(element.Element("Speed").Value, CultureInfo.InvariantCulture),
                Deceleration = float.Parse(element.Element("Deceleration").Value, CultureInfo.InvariantCulture)
            }, true));
        }

        /// <summary>
        /// TASC/ATO 出力値取得メソッド (TASC_Updateの後に呼び出すこと)
        /// </summary>
        /// <returns>TrainCrewへ出力する値</returns>
        public TASCOutput GetOutput()
        {
            TASCOutput output = new TASCOutput();

            if (IsSMEEBrake)
            {
                if (!IsTASCEnable && SAPPressure > 0.0f)
                {
                    // SAP圧初期化
                    SAPPressure = 0.0f;
                    output.SAPPressure = SAPPressure;
                }
                else if (IsTASCEnable && isSAPReset)
                {
                    // SAP圧初期化
                    isSAPReset = false;
                    SAPPressure = 0.0f;
                    output.SAPPressure = SAPPressure;
                }
                else if (IsTASCEnable && SAPPressure > 0.0f)
                {
                    // SAP圧出力
                    output.SAPPressure = SAPPressure;
                }
                else
                {
                    // ATOノッチ出力
                    output.Notch = TASCNotch < 0 ? TASCNotch : ATONotch;
                }
            }
            else
            {
                if (!IsTASCEnable && TASCNotch < 0)
                {
                    // ATOノッチ初期化
                    TASCNotch = 0;
                    output.Notch = TASCNotch;
                }
                else
                {
                    // ATOノッチ出力
                    output.Notch = TASCNotch < 0 ? TASCNotch : ATONotch;
                }
            }

            // レバーサ出力 (指令があれば1回のみ出力)
            output.Reverser = reverserCommand;
            reverserCommand = null;

            return output;
        }

        /// <summary>
        /// TASC 演算メソッド
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <param name="signal">信号機状態</param>
        public void Update(TrainState state, string signalName)
        {
            float speed = state.Speed;
            float remainingDistance = state.nextStaDistance;
            string stopType = state.nextStopType;
            float dist = remainingDistance > 0.0f ? remainingDistance : 0.0f;

            // ブレーキ曲線の出力段数初期化
            brakingCurveOutputNotch = 0;

            // 車両形式判定
            trainSpec = TrainSpec.Find(state.CarStates[0].CarModel);
            IsTwoHandle = trainSpec.IsTwoHandle;
            IsSMEEBrake = trainSpec.IsSMEEBrake;

            // 現在位置の勾配による加速度取得 (TrainCrewの勾配は下り勾配が負)
            pitchAcceleration = -state.gradient / gradientAccelerationCoefficient;
            // 現在加速度演算
            DateTime updateTime = DateTime.UtcNow;
            updateInterval = 0.0f;
            if (lastUpdateTime.HasValue && updateTime > lastUpdateTime.Value)
            {
                updateInterval = (float)(updateTime - lastUpdateTime.Value).TotalSeconds;
                currentAcceleration = (speed - currentSpeed) / updateInterval;
            }

            // 速度制御の空走時間の残りを経過時間分減らす
            limitFreeRunningRemain = Math.Max(0.0f, limitFreeRunningRemain - updateInterval);
            lastUpdateTime = updateTime;
            currentSpeed = speed;
            carCount = state.CarStates.Count;

            // ATO有効判定
            if (!IsATOEnable)
            {
                ATONotch = 0;
                ATOPhase = ATOPhase.Release;
                savedATOPhase = ATOPhase.Release;
                atoPhaseReturnTime = null;
                isATOMaxSpeedReached = false;
                EndATOStarting();
                ReleaseGradientStart();
            }
            // TASC有効判定
            if (!IsTASCEnable)
            {
                PatternSpeed = 120.0f;
                LimitPatternSpeed = 120.0f;
                Deceleration = 0.0f;
                upcomingLimitSpeed = 0.0f;
                upcomingLimitDistance = 0.0f;
                GradientAverage = 0.0f;
                stoppingPattern = 0.0f;
                stoppingReductionPattern = 0.0f;
                StandbyBrakingDistance = 700.0f;
                targetLimitSpeed = 0.0f;
                targetLimitDistance = 0.0f;
                TASCPhase = TASCPhase.Release;
                savedTASCPhase = TASCPhase.Release;
                additionalOperation = TASCOperation.None;
                IsTASCOperation = false;
                IsTASCBraking = false;
                isStoppedStation = false;
                isSAPReset = false;
                ClearHoldLimit();
                ResetBrakingCurveNotch();
                ReleaseReverserNeutral();
                wasStopControl = false;
                wasSpeedControl = false;
                ResetLimitControlNotch();
                ResetSuppressNotch();
                ReleaseGradientStart();
                return;
            }

            // 上下方向取得
            trainDirection = GetDirection(state);

            // 停止位置オフセット取得
            stopPositionOffset = GetStopPositionOffset(state);

            // ブレーキ曲線取得
            UpdateBrakingCurve(state);

            // TASCパターンモード設定
            float patternOffset = (TASCPatternMode == TASCPatternMode.High) ? 0.4f : (TASCPatternMode == TASCPatternMode.Low) ? -0.5f : 0.0f;

            // TASC制動待機距離演算
            StandbyBrakingDistance = CalcTASCStoppingDistance(speed, stoppingDeceleration) + 200.0f;

            // TASC駅停車判定(停止位置範囲内かつ速度が0km/h、ドア開(乗降駅のみ)になったら停車判定)
            if (state.stationList[state.nowStaIndex].stopType == StopType.StopForPassenger && Math.Abs(remainingDistance) <= stopRange && speed.IsZero() && !state.AllClose)
            {
                isStoppedStation = true;
            }
            else if (state.stationList[state.nowStaIndex].stopType == StopType.StopForOperation && Math.Abs(remainingDistance) <= stopRange && speed.IsZero())
            {
                isStoppedStation = true;
            }
            else
            {
                isStoppedStation = false;
            }

            // TASC制限速度取得
            UpdateTASCLimitSpeed(state, dist);

            // TASC勾配平均値演算
            UpdateTASCGradientAverage(state, dist);

            // TASC追加操作取得
            additionalOperation = GetTASCAdditionalOperation(state, dist, stopPositionOffset);

            // TASC速度制限パターン演算
            UpdateTASCLimitSpeedPattern(state, signalName, patternOffset);

            // TASC停車パターン演算
            UpdateTASCStoppingPattern(remainingDistance, dist, stopType, patternOffset);

            // TASC制動ノッチ演算
            UpdateTASCPhase(state, speed, remainingDistance, dist, stopType);

            // ATO力行ノッチ演算
            UpdateATOPhase(state, speed, remainingDistance, dist);

            // レバーサ中立更新
            UpdateReverserNeutral(state, speed);
        }

        /// <summary>
        /// ブレーキ曲線更新メソッド (駅・方向・編成が変わったときだけ読み込まれる)
        /// </summary>
        /// <param name="state">列車の状態</param>
        private void UpdateBrakingCurve(TrainState state)
        {
            // 上下方向が判定不能ならブレーキ曲線を使用しない
            if (trainDirection == TrainDirection.Unknown)
            {
                brakingCurve = null;
                airBrakingCurve = null;
                return;
            }

            BrakingCurveRequest request = new BrakingCurveRequest
            {
                StationName = state.nextStaName,
                DirectionKey = (trainDirection == TrainDirection.Up) ? 1 : 0,
                Model = trainSpec.Model,
                FormationKey = BrakingCurveFormation.GetKey(state.CarStates),
                CarCount = state.CarStates?.Count ?? 0,
            };

            // 読み込み要求 (読み込み済みでなければバックグラウンドで読み込む)
            brakingCurveRepository.Request(request);
            brakingCurve = brakingCurveRepository.Get(request);

            // 空気ブレーキのみのブレーキ曲線は電磁直通ブレーキ車のみ読み込み (レバーサ中立時に使用)
            if (IsSMEEBrake)
            {
                airBrakingCurveRepository.Request(request);
                airBrakingCurve = airBrakingCurveRepository.Get(request);
            }
            else
            {
                airBrakingCurve = null;
            }
        }

        /// <summary>
        /// 段数判定に使用するブレーキ曲線取得メソッド
        /// (レバーサ中立中は空気ブレーキのみのブレーキ曲線を使用する)
        /// </summary>
        /// <returns>ブレーキ曲線 (無ければnull)</returns>
        private BrakingCurveSet GetActiveBrakingCurve()
        {
            return (IsReverserNeutral && airBrakingCurve != null) ? airBrakingCurve : brakingCurve;
        }

        /// <summary>
        /// TASC 制限速度更新メソッド
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <param name="dist">停止位置までの残り距離[m] (0m未満は0m)</param>
        private void UpdateTASCLimitSpeed(TrainState state, float dist)
        {
            // TASC制限速度取得
            GetTASCLimitSpeed(state, dist, stopPositionOffset, out float xmlLimitSpeed, out float xmlLimitDistance);
            if ((state.nextSpeedLimit >= 0.0f) && state.nextSpeedLimit <= xmlLimitSpeed)
            {
                upcomingLimitSpeed = state.nextSpeedLimit;
                upcomingLimitDistance = state.nextSpeedLimitDistance;
            }
            else
            {
                upcomingLimitSpeed = xmlLimitSpeed;
                upcomingLimitDistance = xmlLimitDistance;
            }

            // TASC保持中の速度制限更新
            UpdateHoldLimit(state);
        }

        /// <summary>
        /// TASC 勾配平均値更新メソッド
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <param name="dist">停止位置までの残り距離[m] (0m未満は0m)</param>
        private void UpdateTASCGradientAverage(TrainState state, float dist)
        {
            // TASC残距離取得用
            int tascFixedPointDistance = 1000;
            if (dist < 50) { tascFixedPointDistance = 50; }
            else if (dist < 150) { tascFixedPointDistance = 150; }
            else if (dist < 300) { tascFixedPointDistance = 300; }
            else if (dist < 600) { tascFixedPointDistance = 600; }

            // TASC勾配平均値演算
            GradientAverage = CalcAverageGradientToAbsolutePosition(state, tascFixedPointDistance, 0.0f, stopPositionOffset);
        }

        /// <summary>
        /// TASC 速度制限パターン更新メソッド
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <param name="signalName">信号機名</param>
        /// <param name="patternOffset">パターン減速度オフセット[km/h/s]</param>
        private void UpdateTASCLimitSpeedPattern(TrainState state, string signalName, float patternOffset)
        {
            // TASC速度制限パターン演算
            if (upcomingLimitSpeed < state.speedLimit)
            {
                targetLimitSpeed = upcomingLimitSpeed;

                // 出発信号機以外の停止信号ならR0標識手前を目標にする
                float calcTargetLimitDistance = (upcomingLimitDistance > 0.0f) ? upcomingLimitDistance : 0.0f;
                if (targetLimitSpeed.IsZero() && !signalName.Contains("出発"))
                {
                    targetLimitDistance = ((calcTargetLimitDistance - 15.0f) > 0.0f) ? (calcTargetLimitDistance - 15.0f) : 0.0f;
                }
                // 出発信号機の停止信号なら信号機建植位置を目標にする
                else if (targetLimitSpeed.IsZero() && signalName.Contains("出発"))
                {
                    targetLimitDistance = calcTargetLimitDistance;
                }
                // それ以外は10m手前を目標にする
                else
                {
                    targetLimitDistance = calcTargetLimitDistance - 10.0f;
                }

                // 速度制限パターン演算
                float calcLimitSpeedPattern = CalcTASCLimitSpeedPattern(targetLimitSpeed, targetLimitDistance, limitSpeedDeceleration + patternOffset);
                // 最も低い制限速度を選択
                if (calcLimitSpeedPattern > state.speedLimit)
                {
                    LimitPatternSpeed = state.speedLimit;
                }
                else if (calcLimitSpeedPattern > targetLimitSpeed)
                {
                    LimitPatternSpeed = calcLimitSpeedPattern;
                }
                else
                {
                    LimitPatternSpeed = targetLimitSpeed;
                }
            }
            else
            {
                targetLimitSpeed = state.speedLimit;
                targetLimitDistance = 0.0f;

                LimitPatternSpeed = targetLimitSpeed;
            }

            // TASC保持中の速度制限パターン演算
            foreach (HoldLimit holdLimit in holdLimitList)
            {
                // 10m手前を目標にする
                float calcHoldLimitDistance = ((holdLimit.Distance - 10.0f) > 0.0f) ? (holdLimit.Distance - 10.0f) : 0.0f;
                float calcHoldLimitPattern = CalcTASCLimitSpeedPattern(holdLimit.Limit, calcHoldLimitDistance, limitSpeedDeceleration + patternOffset);

                // 最も低い制限速度を選択
                if (calcHoldLimitPattern < LimitPatternSpeed)
                {
                    targetLimitSpeed = holdLimit.Limit;
                    targetLimitDistance = calcHoldLimitDistance;
                    LimitPatternSpeed = calcHoldLimitPattern;
                }
            }
        }

        /// <summary>
        /// TASC 停車パターン更新メソッド
        /// </summary>
        /// <param name="remainingDistance">停止位置までの残り距離[m]</param>
        /// <param name="dist">停止位置までの残り距離[m] (0m未満は0m)</param>
        /// <param name="stopType">次駅の停車種別</param>
        /// <param name="patternOffset">パターン減速度オフセット[km/h/s]</param>
        private void UpdateTASCStoppingPattern(float remainingDistance, float dist, string stopType, float patternOffset)
        {
            // TASC停車パターン演算
            if (stopType.Contains("停車") && remainingDistance < StandbyBrakingDistance)
            {
                // 停車パターン演算
                stoppingPattern = CalcTASCStoppingPattern(dist, stoppingDeceleration + patternOffset);
                // 停車軽減パターン演算
                if (TASCPatternMode == TASCPatternMode.High)
                {
                    stoppingReductionPattern = CalcTASCStoppingReductionPattern(dist, stoppingReductionDeceleration + patternOffset);
                }
                else
                {
                    stoppingReductionPattern = CalcTASCStoppingReductionPattern(dist, stoppingReductionDeceleration);
                }
                // 停車軽減パターン移行判定
                if (stoppingPattern > stoppingReductionPattern)
                {
                    PatternSpeed = stoppingPattern;
                }
                else
                {
                    PatternSpeed = stoppingReductionPattern;
                }
            }
            else
            {
                PatternSpeed = 120.0f;
                Deceleration = 0.0f;
                stoppingPattern = 0.0f;
                stoppingReductionPattern = 0.0f;
            }
        }

        /// <summary>
        /// TASC 動作フェーズ更新メソッド (制動ノッチ演算)
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <param name="speed">現在速度[km/h]</param>
        /// <param name="remainingDistance">停止位置までの残り距離[m]</param>
        /// <param name="dist">停止位置までの残り距離[m] (0m未満は0m)</param>
        /// <param name="stopType">次駅の停車種別</param>
        private void UpdateTASCPhase(TrainState state, float speed, float remainingDistance, float dist, string stopType)
        {
            // TASC制動ノッチ演算
            switch (TASCPhase)
            {
                case TASCPhase.Release:
                    // 次駅停車かつ残り距離が制動待機距離を下回ったら制御待機
                    if (stopType.Contains("停車") && remainingDistance < StandbyBrakingDistance)
                    {
                        TASCPhase = TASCPhase.Standby;
                    }
                    // 速度制御開始判定を満たしたら速度制御開始
                    else if (IsSpeedControlStart(speed))
                    {
                        savedTASCPhase = TASCPhase;
                        TASCPhase = TASCPhase.SpeedControl;
                    }
                    // 速度制御が有効かつ追加操作が設定されていたら遷移
                    else if (IsTASCSpeedControlEnable && additionalOperation == TASCOperation.HoldingBrake && state.Pnotch == 0 && ATONotch == 0)
                    {
                        savedTASCPhase = TASCPhase;
                        TASCPhase = TASCPhase.HoldingControl;
                    }
                    break;
                case TASCPhase.Standby:
                    // 停車制御開始判定を満たしたら停車制御開始
                    if (IsStopControlStart(speed, dist, remainingDistance, stopType))
                    {
                        TASCPhase = TASCPhase.StopControl;
                    }
                    // 速度制御開始判定を満たしたら速度制御開始
                    else if (IsSpeedControlStart(speed))
                    {
                        savedTASCPhase = TASCPhase;
                        TASCPhase = TASCPhase.SpeedControl;
                    }
                    // 速度制御が有効かつ追加操作が設定されていたら遷移
                    else if (IsTASCSpeedControlEnable && additionalOperation == TASCOperation.HoldingBrake && state.Pnotch == 0 && ATONotch == 0)
                    {
                        savedTASCPhase = TASCPhase;
                        TASCPhase = TASCPhase.HoldingControl;
                    }
                    break;
                case TASCPhase.StopControl:
                    // 次駅停車でなくなったら(通過駅へ次駅が変わった場合など)解除
                    if (!stopType.Contains("停車"))
                    {
                        ReleaseStopControl();
                    }
                    // 停車軽減パターンに移行したら制動(低減)
                    else if (stoppingReductionPattern >= stoppingPattern)
                    {
                        TASCPhase = TASCPhase.StopControlReduction;
                    }
                    // 停止位置範囲外で停車した場合は制御待機へ遷移
                    else if (stopRange <= Math.Abs(remainingDistance) && speed.IsZero())
                    {
                        TASCNotch = 0;
                        isSAPReset = true;
                        TASCPhase = TASCPhase.Standby;
                    }
                    else
                    {
                        TASCNotch = CalcTASCNotch(speed, dist);
                        SAPPressure = CalcTASCSAP(speed, dist);
                    }
                    break;
                case TASCPhase.StopControlReduction:
                    // 次駅停車でなくなったら(通過駅へ次駅が変わった場合など)解除
                    if (!stopType.Contains("停車"))
                    {
                        ReleaseStopControl();
                    }
                    // 停止位置範囲内かつ速度が0km/h、ドア開(乗降駅のみ)になったら停車判定
                    else if (isStoppedStation)
                    {
                        // ツーハンドル車は別処理
                        if (IsTwoHandle)
                        {
                            TASCNotch = -4;
                        }
                        else
                        {
                            TASCNotch = -5;
                        }
                        isSAPReset = true;
                        TASCPhase = TASCPhase.Stopped;
                    }
                    // 停止位置範囲外で停車した場合は制御待機へ遷移
                    else if (stopRange <= Math.Abs(remainingDistance) && speed.IsZero())
                    {
                        TASCNotch = 0;
                        isSAPReset = true;
                        TASCPhase = TASCPhase.Standby;
                    }
                    else
                    {
                        TASCNotch = CalcTASCNotch(speed, dist);
                        SAPPressure = CalcTASCSAP(speed, dist);
                    }
                    break;
                case TASCPhase.SpeedControl:
                    // 停車制御開始判定を満たしたら停車制御開始
                    if (IsStopControlStart(speed, dist, remainingDistance, stopType))
                    {
                        TASCPhase = TASCPhase.StopControl;
                        savedTASCPhase = TASCPhase.Release;
                    }
                    // 段数別減速度情報があれば、減速距離から段数を判定
                    else if (IsTASCSpeedControlEnable && GetLimitDecelerationTable() != null)
                    {
                        int notch = CalcLimitControlNotch(speed);

                        // 目標速度を下回った、または最も弱い段数で余裕があれば解除
                        if (notch == 0)
                        {
                            TASCNotch = 0;
                            isSAPReset = true;
                            TASCPhase = savedTASCPhase;
                            savedTASCPhase = TASCPhase.Release;
                        }
                        else
                        {
                            TASCNotch = -Math.Min(notch, 7);
                            SAPPressure = Math.Min(notch * trainSpec.SAPPressurePerNotch, trainSpec.MaxPressure);
                        }
                    }
                    // 速度制御が無効または現在速度が速度制限パターンを下回ったら解除
                    else if (!IsTASCSpeedControlEnable || (int)LimitPatternSpeed > (int)speed)
                    {
                        TASCNotch = 0;
                        isSAPReset = true;
                        TASCPhase = savedTASCPhase;
                        savedTASCPhase = TASCPhase.Release;
                    }
                    else
                    {
                        TASCNotch = CalcTASCLimitSpeedNotch(speed, targetLimitSpeed, targetLimitDistance);
                        SAPPressure = CalcTASCLimitSpeedSAP(speed, targetLimitSpeed, targetLimitDistance);
                    }
                    break;
                case TASCPhase.HoldingControl:
                    // 停車制御開始判定を満たしたら停車制御開始
                    if (IsStopControlStart(speed, dist, remainingDistance, stopType))
                    {
                        TASCPhase = TASCPhase.StopControl;
                    }
                    // 速度制御開始判定を満たしたら速度制御開始
                    else if (IsSpeedControlStart(speed))
                    {
                        savedTASCPhase = TASCPhase;
                        TASCPhase = TASCPhase.SpeedControl;
                    }
                    // 速度制御が無効 or 力行操作 or 追加操作が消去されたら解除
                    else if (!IsTASCSpeedControlEnable || 0 < state.Pnotch || 0 < ATONotch || additionalOperation != TASCOperation.HoldingBrake)
                    {
                        TASCNotch = 0;
                        isSAPReset = true;
                        TASCPhase = savedTASCPhase;
                        savedTASCPhase = TASCPhase.Release;
                    }
                    else
                    {
                        // ツーハンドル車は勾配・目標速度に応じた抑速段とブレーキを出力
                        if (IsTwoHandle)
                        {
                            int lastSuppressNotch = SuppressNotch;
                            float lastSuppressBrakeNotch = suppressBrakeNotch;
                            UpdateSuppressNotch(speed);

                            // 抑速開始時・ブレーキ解除時はSAP圧を初期化
                            if (suppressBrakeNotch <= 0.0f && (lastSuppressNotch == 0 || lastSuppressBrakeNotch > 0.0f)) { isSAPReset = true; }
                            TASCNotch = IsSMEEBrake ? 0 : -(int)suppressBrakeNotch;
                            SAPPressure = IsSMEEBrake ? suppressBrakeNotch * trainSpec.SAPPressurePerNotch : 0.0f;
                        }
                        else
                        {
                            TASCNotch = -1;
                        }
                    }
                    break;
                case TASCPhase.Stopped:
                    // 力行段投入で解除
                    if (0 < state.Pnotch || 0 < ATONotch)
                    {
                        TASCNotch = 0;
                        SAPPressure = 0.0f;
                        TASCPhase = TASCPhase.Release;
                        savedTASCPhase = TASCPhase.Release;
                    }
                    break;
                default:
                    break;
            }

            // 停車制御以外ではブレーキ曲線の段数保持を解除
            if (TASCPhase != TASCPhase.StopControl && TASCPhase != TASCPhase.StopControlReduction)
            {
                ResetBrakingCurveNotch();
            }

            // 抑速制御以外では抑速段を解除
            if (TASCPhase != TASCPhase.HoldingControl)
            {
                ResetSuppressNotch();
            }

            // 速度制御以外では速度制御の段数保持を解除
            if (TASCPhase != TASCPhase.SpeedControl)
            {
                ResetLimitControlNotch();
            }

            // TASC動作判定更新
            IsTASCOperation = (TASCPhase != TASCPhase.Release);
            IsTASCBraking = (TASCPhase == TASCPhase.StopControl || TASCPhase == TASCPhase.StopControlReduction || TASCPhase == TASCPhase.SpeedControl);
        }

        /// <summary>
        /// ATO 動作フェーズ更新メソッド (力行ノッチ演算)
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <param name="speed">現在速度[km/h]</param>
        /// <param name="remainingDistance">停止位置までの残り距離[m]</param>
        /// <param name="dist">停止位置までの残り距離[m] (0m未満は0m)</param>
        private void UpdateATOPhase(TrainState state, float speed, float remainingDistance, float dist)
        {
            // ATO最高速度取得
            lastATOMaxSpeed = atoMaxSpeed;
            atoMaxSpeed = GetATOMaxSpeed(state, dist, stopPositionOffset);

            // ATO遅延遷移判定
            if (atoPhaseReturnTime.HasValue && atoPhaseReturnTime.Value <= DateTime.UtcNow)
            {
                ReturnATOPhase();
            }

            // ATO力行ノッチ演算
            switch (ATOPhase)
            {
                case ATOPhase.Release:
                    // ATO有効判定なら制御待機へ遷移
                    if (IsATOEnable)
                    {
                        ATOPhase = ATOPhase.Standby;
                    }
                    break;
                case ATOPhase.Standby:
                    // 停止位置範囲内かつ速度が0km/h、ドア開(乗降駅のみ)になったら駅停車判定
                    if (isStoppedStation)
                    {
                        ATONotch = 0;
                        atoStoppedStationName = state.nextStaName;
                        ATOPhase = ATOPhase.StationStop;
                    }
                    // 停止位置範囲外で停車した場合は機外停車判定
                    else if (stopRange <= Math.Abs(remainingDistance) && speed.IsZero())
                    {
                        ATONotch = 0;
                        ATOPhase = ATOPhase.OutsideStop;
                    }
                    // 最高速度が上方に更新されたら最高速度到達フラグを解除
                    else if (isATOMaxSpeedReached && (lastATOMaxSpeed < atoMaxSpeed))
                    {
                        isATOMaxSpeedReached = false;
                        ATOPhase = ATOPhase.Acceleration;
                    }
                    // 最高速度に到達していなければ加速制御へ遷移
                    else if (!isATOMaxSpeedReached)
                    {
                        ATOPhase = ATOPhase.Acceleration;
                    }
                    // TASCブレーキ未動作かつ指定速度を下回ったら加速制御へ遷移
                    else if (!IsTASCBraking && (speed <= (atoMaxSpeed - 5.0f)))
                    {
                        isATOMaxSpeedReached = false;
                        ATOPhase = ATOPhase.Acceleration;
                    }
                    break;
                case ATOPhase.Acceleration:
                    // 発車中判定 (動き出すか上限時間を超えるまで機外停車判定を行わない)
                    if (isATOStarting)
                    {
                        if (!atoStartDeadline.HasValue)
                        {
                            atoStartDeadline = DateTime.UtcNow.AddSeconds(atoStartTimeout);

                            // 上り勾配時は勾配起動
                            if (GradientAverage >= 15.0f)
                            {
                                IsGradientStart = true;
                            }
                        }
                        else if (!speed.IsZero() || atoStartDeadline.Value <= DateTime.UtcNow)
                        {
                            EndATOStarting();
                        }
                    }

                    // 停止位置範囲内かつ速度が0km/h、ドア開(乗降駅のみ)になったら駅停車判定
                    if (isStoppedStation)
                    {
                        ATONotch = 0;
                        EndATOStarting();
                        ReleaseGradientStart();
                        atoStoppedStationName = state.nextStaName;
                        ATOPhase = ATOPhase.StationStop;
                    }
                    // 停止位置範囲外で停車した場合は機外停車判定
                    else if (!isATOStarting && !IsGradientStart && stopRange <= Math.Abs(remainingDistance) && speed.IsZero())
                    {
                        ATONotch = 0;
                        ATOPhase = ATOPhase.OutsideStop;
                    }
                    // 停車パターン・速度制御パターンに接近したら制御待機へ遷移
                    else if ((PatternSpeed <= speed && speed < PatternSpeed + 10.0f)
                        || (IsTASCSpeedControlEnable && (int)LimitPatternSpeed <= speed && speed < (int)LimitPatternSpeed + 10.0f))
                    {
                        ATONotch = 0;
                        isATOMaxSpeedReached = true;
                        EndATOStarting();
                        ReleaseGradientStart();
                        ATOPhase = ATOPhase.Standby;
                    }
                    // 最高速度に到達したら制御待機へ遷移
                    else if ((atoMaxSpeed <= 70.0f && (atoMaxSpeed - 2.0f) <= speed)
                        || (atoMaxSpeed > 70.0f && (atoMaxSpeed - 1.0f) <= speed))
                    {
                        ATONotch = 0;
                        isATOMaxSpeedReached = true;
                        EndATOStarting();
                        ReleaseGradientStart();
                        ATOPhase = ATOPhase.Standby;
                    }
                    else
                    {
                        // 勾配起動使用中なら解除
                        if (!speed.IsZero())
                        {
                            ReleaseGradientStart();
                        }
                        // 制限速度に応じた力行ノッチを出力
                        ATONotch = GetATONotch(atoMaxSpeed);
                    }
                    break;
                case ATOPhase.StationStop:
                    // 全ドア閉かつ停止位置情報が次駅へ更新されたら加速制御へ遷移
                    if ((!IsATOStartButtonControl || (IsATOStartButtonControl && IsATOStartButtonActive))
                        && state.AllClose
                        && state.nextStaName != atoStoppedStationName
                        && stopRange < Math.Abs(remainingDistance)
                        && state.Bnotch == 0
                        && state.Pnotch == 0)
                    {
                        isATOMaxSpeedReached = false;
                        isATOStarting = true;

                        if (IsATOStartButtonControl)
                        {
                            ATOPhase = ATOPhase.Acceleration;
                            savedATOPhase = ATOPhase.Release;
                        }
                        else
                        {
                            savedATOPhase = ATOPhase.Acceleration;
                            ATOPhase = ATOPhase.ResponseWait;
                            // 0.5秒後に加速制御へ遷移
                            ReserveATOPhaseReturn(0.5f);
                        }
                    }
                    break;
                case ATOPhase.OutsideStop:
                    // 指定速度を下回ったら加速制御へ遷移
                    if ((!IsATOStartButtonControl || (IsATOStartButtonControl && IsATOStartButtonActive))
                        && ((speed <= (atoMaxSpeed - 10.0f)) || ((ATOPatternMode == ATOPatternMode.Recovery) && (speed <= (atoMaxSpeed - 5.0f))))
                        && state.Bnotch == 0
                        && state.Pnotch == 0)
                    {
                        isATOMaxSpeedReached = false;
                        isATOStarting = true;
                        ATOPhase = ATOPhase.Acceleration;
                    }
                    break;
                default:
                    break;
            }
        }

        /// <summary>
        /// TASC 停車用出力ノッチ演算メソッド
        /// </summary>
        /// <param name="nowSpeed">現在速度[km/h]</param>
        /// <param name="distance">停止位置までの残り距離[m]</param>
        /// <returns>出力ノッチ (制動側は負の値)</returns>
        private int CalcTASCNotch(float nowSpeed, float distance)
        {
            // 距離オフセット設定
            float dist = distance;
            if (stoppingPattern > stoppingReductionPattern) { dist = distance - distanceOffset; }

            // 現在速度における停止位置までの減速度算出
            Deceleration = CalcTASCDeceleration(nowSpeed, 0.0f, dist);

            // 演算減速度に最も近い段数のインデックスを取得 (ブレーキ曲線があれば曲線から判定)
            // (ブレーキ曲線の判定距離は、停止位置に近づくほど小さくなる目標距離補正を差し引いた距離)
            int index = CalcTASCNotchIndex(nowSpeed, PatternSpeed, distance - GetBrakingCurveDistanceOffset(distance));

            // ツーハンドル車は別処理
            if (IsTwoHandle)
            {
                // B1以下は出力しない
                if (index == 0) { index = 1; }
                // 低速時はB4以上出力しない
                if (5.0f > nowSpeed && index > 4) { index = 4; }
                // 停止直前にB2へ移行
                if (2.5f > nowSpeed && index > 2) { index = 2; }
                // 停止時にB1へ移行(下り勾配以外)
                if (1.0f > nowSpeed && index > 1 && GradientAverage > -5.0f) { index = 1; }
            }
            else
            {
                // B1以下は出力しない
                if (index == 1 || index == 0) { index = 2; }
                // 低速時はB4以上出力しない
                if (5.0f > nowSpeed && index > 5) { index = 5; }
                // 停止直前にB2へ移行
                if (2.5f > nowSpeed && index > 3) { index = 3; }
                // 停止時にB1へ移行(下り勾配以外)
                if (1.0f > nowSpeed && index > 2 && GradientAverage > -5.0f) { index = 2; }
            }
            // 非常ブレーキはB6扱い
            if (index >= 8) { index = 7; }

            return -index;
        }

        /// <summary>
        /// TASC 速度制限用出力ノッチ演算メソッド
        /// </summary>
        /// <param name="nowSpeed">現在速度[km/h]</param>
        /// <param name="limitSpeed">制限速度[km/h]</param>
        /// <param name="distance">制限速度までの残り距離[m]</param>
        /// <returns>出力ノッチ (制動側は負の値)</returns>
        private int CalcTASCLimitSpeedNotch(float nowSpeed, float limitSpeed, float distance)
        {
            float dist = distance;

            // 現在速度における制限速度までの減速度算出
            Deceleration = CalcTASCDeceleration(nowSpeed, limitSpeed, dist);

            // 演算減速度に最も近い段数のインデックスを取得
            int index = CalcTASCNotchIndex(nowSpeed, LimitPatternSpeed);

            // ツーハンドル車は別処理
            if (IsTwoHandle)
            {
                // B1以下は出力しない
                if (index == 0) { index = 1; }
                // 制限速度との差が小さい時はB4以下を出力
                if (Math.Abs(limitSpeed - nowSpeed) < 5.0f && index > 4) { index = 4; }
            }
            else
            {
                // B1以下は出力しない
                if (index == 1 || index == 0) { index = 2; }
                // 制限速度との差が小さい時はB4以下を出力
                if (Math.Abs(limitSpeed - nowSpeed) < 5.0f && index > 5) { index = 5; }
            }
            // 非常ブレーキはB6扱い
            if (index >= 8) { index = 7; }

            return -index;
        }

        /// <summary>
        /// TASC 演算減速度に最も近い段数のインデックス取得メソッド
        /// </summary>
        /// <param name="nowSpeed">現在速度[km/h]</param>
        /// <param name="patternSpeed">パターン速度[km/h]</param>
        /// <param name="curveDistance">ブレーキ曲線で判定する場合の停止位置までの残り距離[m] (曲線を使わない場合はnull)</param>
        /// <returns>段数のインデックス</returns>
        private int CalcTASCNotchIndex(float nowSpeed, float patternSpeed, float? curveDistance = null)
        {
            int index;

            // ブレーキ曲線使用時に停車制御(低減)に移行したら停止直前判定に切り替え (停車制御の終了まで継続)
            if (curveDistance.HasValue && GetActiveBrakingCurve() != null && TASCPhase == TASCPhase.StopControlReduction) { isFinalApproach = true; }

            // ブレーキ曲線があれば、曲線と現在速度の比較で段数を上げ下げして出力 (停止直前判定中は使用しない)
            int curveIndex = 0;
            bool isBrakingCurve = curveDistance.HasValue && !isFinalApproach && TryCalcBrakingCurveNotchStep(nowSpeed, curveDistance.Value, out curveIndex);
            if (isBrakingCurve)
            {
                index = curveIndex;
                brakingCurveOutputNotch = curveIndex;
            }
            else
            {
                // 減速度[km/h/s]に変換した配列を生成 (勾配補正は必要減速度側で実施)
                float[] constDecelerations = trainSpec.ConstDeceleration;
                List<float> notchDecelerations = constDecelerations.Select(i => i * trainSpec.MaxDeceleration).ToList();

                if (isFinalApproach)
                {
                    // 停止直前判定中は、演算減速度を超えない範囲で最も強い段数のインデックスを出力
                    // (弱めの段数で停止位置に近づき、不足すれば毎周期の判定で強くする)
                    index = 0;
                    for (int i = 0; i < notchDecelerations.Count; i++)
                    {
                        if (notchDecelerations[i] <= Deceleration) { index = i; }
                    }
                }
                else
                {
                    // 演算減速度に最も近い段数のインデックスを出力
                    index = CalcUtility.FindClosestIndex(notchDecelerations, Deceleration);
                }
            }

            // TASC演算速度との差が大きければ出力ノッチを+1
            // (ブレーキ曲線の段数は現在速度で止まれる段数、停止直前判定中は現在速度から演算した段数のため、速度超過分は判定済みとして補正しない)
            if (!isBrakingCurve && !isFinalApproach && (patternSpeed + 2.0f) < nowSpeed)
            {
                index++;
            }

            // 停止直前判定中は、ブレーキ曲線使用時と同じく段数からSAP圧力値を算出する
            if (isFinalApproach)
            {
                brakingCurveOutputNotch = index;
            }

            return index;
        }

        /// <summary>
        /// TASC 停車用出力SAP圧力演算メソッド
        /// </summary>
        /// <param name="nowSpeed">現在速度[km/h]</param>
        /// <param name="distance">停止位置までの残り距離[m]</param>
        /// <returns>出力SAP圧力値[kPa]</returns>
        private float CalcTASCSAP(float nowSpeed, float distance)
        {
            // 距離オフセット設定
            float dist = distance;
            if (stoppingPattern > stoppingReductionPattern) { dist = distance - distanceOffset; }

            // 最大減速度[km/h/s]を取得
            float specMaxDeceleration = trainSpec.MaxDeceleration;

            // 最大SAP圧力値[kPa]を取得
            float specMaxPressure = trainSpec.MaxPressure;

            // 現在速度における停止位置までの減速度算出
            Deceleration = CalcTASCDeceleration(nowSpeed, 0.0f, dist);

            // 減速度からSAP圧力値を算出 (ブレーキ曲線で段数を判定した場合は段数×1段あたりのSAP圧力値)
            float pressure;
            if (brakingCurveOutputNotch > 0)
            {
                pressure = brakingCurveOutputNotch * trainSpec.SAPPressurePerNotch;
            }
            else
            {
                pressure = (Deceleration / specMaxDeceleration) * specMaxPressure;
            }

            // 50kPa以下は出力しない
            if (pressure <= 50.0f) { pressure = 50.0f; }
            // 低速時は200kPa以上出力しない
            if (5.0f > nowSpeed && pressure > 200.0f) { pressure = 200.0f; }
            // 停止直前に100kPaへ移行
            if (2.5f > nowSpeed && pressure > 100.0f) { pressure = 100.0f; }
            // 停止時に50kPaへ移行(下り勾配以外)
            if (1.0f > nowSpeed && pressure > 50.0f && GradientAverage > -5.0f) { pressure = 50.0f; }
            // 非常ブレーキは最大圧力扱い
            if (pressure > specMaxPressure) { pressure = specMaxPressure; }

            return pressure;
        }

        /// <summary>
        /// TASC 速度制限用出力SAP圧力演算メソッド
        /// </summary>
        /// <param name="nowSpeed">現在速度[km/h]</param>
        /// <param name="limitSpeed">制限速度[km/h]</param>
        /// <param name="distance">制限速度までの残り距離[m]</param>
        /// <returns>出力SAP圧力値[kPa]</returns>
        private float CalcTASCLimitSpeedSAP(float nowSpeed, float limitSpeed, float distance)
        {
            float dist = distance;

            // 最大減速度[km/h/s]を取得
            float specMaxDeceleration = trainSpec.MaxDeceleration;

            // 最大SAP圧力値[kPa]を取得
            float specMaxPressure = trainSpec.MaxPressure;

            // 現在速度における制限速度までの減速度算出
            Deceleration = CalcTASCDeceleration(nowSpeed, limitSpeed, dist);

            // 減速度からSAP圧力値を算出
            float pressure = (Deceleration / specMaxDeceleration) * specMaxPressure;

            // 50kPa以下は出力しない
            if (pressure <= 50.0f) { pressure = 50.0f; }
            // 非常ブレーキは最大圧力扱い
            if (pressure > specMaxPressure) { pressure = specMaxPressure; }

            return pressure;
        }

        /// <summary>
        /// TASC ブレーキ曲線による段数の上げ下げ判定メソッド
        /// (上下の段数の曲線と現在速度を比較して1段ずつ変更する)
        /// </summary>
        /// <param name="nowSpeed">現在速度[km/h]</param>
        /// <param name="distance">停止位置までの残り距離[m]</param>
        /// <param name="index">段数のインデックス</param>
        /// <returns>判定できればtrue (ブレーキ曲線が無い場合はfalse)</returns>
        private bool TryCalcBrakingCurveNotchStep(float nowSpeed, float distance, out int index)
        {
            index = 0;
            BrakingCurveSet curve = GetActiveBrakingCurve();
            if (curve == null) { return false; }

            // 常用最大段数 (末尾は非常ブレーキ)
            int maxNotch = trainSpec.ConstDeceleration.Length - 2;
            int minNotch = curve.FindNotch(0, 1, maxNotch, trainSpec.ConstDeceleration);
            if (minNotch < 0) { return false; }

            DateTime now = DateTime.UtcNow;
            if (brakingCurveNotch <= 0)
            {
                // 制動開始時は開始段数から
                brakingCurveNotch = GetBrakingCurveStartNotch(curve, nowSpeed, minNotch, maxNotch);
                brakingCurveNotchHoldDeadline = now.AddSeconds(brakingCurveNotchHoldTime);
            }
            else if (brakingCurveNotchHoldDeadline == null || now >= brakingCurveNotchHoldDeadline.Value)
            {
                // 現在速度が上の段数の曲線に近づいたら1段上げ、下の段数の曲線に近づいたら1段下げる
                float threshold = Math.Min(1.0f, nowSpeed / 50.0f);
                int upNotch = curve.FindNotch(brakingCurveNotch, 1, maxNotch, trainSpec.ConstDeceleration);
                int downNotch = curve.FindNotch(brakingCurveNotch, -1, maxNotch, trainSpec.ConstDeceleration);

                if (upNotch > 0 && curve.TryGetSpeed(upNotch, distance, out float upSpeed) && upSpeed - nowSpeed < threshold)
                {
                    brakingCurveNotch = upNotch;
                    brakingCurveNotchHoldDeadline = now.AddSeconds(brakingCurveNotchHoldTime);
                }
                else if (downNotch >= minNotch && curve.TryGetSpeed(downNotch, distance, out float downSpeed) && nowSpeed - downSpeed < threshold)
                {
                    brakingCurveNotch = downNotch;
                    brakingCurveNotchHoldDeadline = now.AddSeconds(brakingCurveNotchHoldTime);
                }
            }

            index = brakingCurveNotch;
            return true;
        }

        /// <summary>
        /// TASC ブレーキ曲線の制動開始段数取得メソッド
        /// (低速域は低い段数から開始する)
        /// </summary>
        /// <param name="curve">ブレーキ曲線</param>
        /// <param name="nowSpeed">現在速度[km/h]</param>
        /// <param name="minNotch">曲線のある最も弱い段数</param>
        /// <param name="maxNotch">常用最大段数</param>
        /// <returns>開始段数 (曲線が無い段数の場合は近い段数)</returns>
        private int GetBrakingCurveStartNotch(BrakingCurveSet curve, float nowSpeed, int minNotch, int maxNotch)
        {
            int notch = IsSMEEBrake ? 6 : 5;
            if (nowSpeed < 10.0f) { notch = 3; }
            else if (nowSpeed < 30.0f) { notch = 4; }

            notch = Math.Max(minNotch, Math.Min(maxNotch, notch));
            if (curve != null && !curve.HasCurve(notch))
            {
                // 曲線が無い段数は弱い側、無ければ強い側の段数を使用
                int weak = curve.FindNotch(notch, -1, maxNotch, trainSpec.ConstDeceleration);
                int strong = curve.FindNotch(notch, 1, maxNotch, trainSpec.ConstDeceleration);
                notch = (weak >= minNotch) ? weak : (strong > 0 ? strong : minNotch);
            }
            return notch;
        }

        /// <summary>
        /// TASC ブレーキ曲線の目標距離補正取得メソッド
        /// (停車時に緩いブレーキにするため停止位置の手前を目標にする。
        ///  補正は停止位置に近づくほど小さくなる)
        /// </summary>
        /// <param name="distance">停止位置までの残り距離[m]</param>
        /// <returns>目標距離補正[m] (残り距離が5m以下、または目標の制限速度が12km/h以下の場合は0)</returns>
        private float GetBrakingCurveDistanceOffset(float distance)
        {
            float offset = 0.0f;
            if (targetLimitSpeed > brakingCurveOffsetLimitSpeed && distance > brakingCurveOffsetMinDistance)
            {
                offset = brakingCurveOffsetBase + Math.Min(brakingCurveOffsetMax, distance * brakingCurveOffsetRate);
            }
            return offset;
        }

        /// <summary>
        /// TASC ブレーキ曲線の空走時間取得メソッド (停車制御・速度制御の判定用)
        /// </summary>
        /// <param name="nowSpeed">現在速度[km/h]</param>
        /// <returns>空走時間[s]</returns>
        private float GetBrakingCurveFreeRunningTime(float nowSpeed)
        {
            // 電磁直通ブレーキ車はレバーサ中立速度未満は空気ブレーキのみ
            if (IsSMEEBrake && IsReverserNeutralEnable && nowSpeed < reverserNeutralSpeed) { return reverserNeutralFreeRunningTime; }

            // ブレーキパターンの実測値 (電磁直通ブレーキ車は電制の立ち上がりを含む)
            return trainSpec.BrakingCurveFreeRunningTime;
        }

        /// <summary>
        /// TASC 停車制御解除メソッド (ブレーキを緩めて解除する)
        /// </summary>
        private void ReleaseStopControl()
        {
            TASCNotch = 0;
            isSAPReset = true;
            TASCPhase = TASCPhase.Release;
            savedTASCPhase = TASCPhase.Release;
        }

        /// <summary>
        /// TASC 停車制御開始判定メソッド
        /// </summary>
        /// <param name="nowSpeed">現在速度[km/h]</param>
        /// <param name="distance">停止位置までの残り距離[m] (0m未満は0m)</param>
        /// <param name="remainingDistance">停止位置までの残り距離[m]</param>
        /// <param name="stopType">次駅の停車種別</param>
        /// <returns>停車制御を開始する場合はtrue</returns>
        /// <remarks>
        /// 次駅停車かつ残り距離が制動待機距離を下回っている場合のみ判定する。
        /// 現在速度が停車パターンを越えたら開始する。
        /// ブレーキ曲線があれば、開始段数の曲線で停止できる距離(空走距離を含む)に
        /// 達した場合も開始する(どちらか早い方)。停車中は開始しない。
        /// </remarks>
        private bool IsStopControlStart(float nowSpeed, float distance, float remainingDistance, string stopType)
        {
            // 次駅停車かつ制動待機距離内でなければ開始しない (通過駅では停車制御を行わない)
            if (!stopType.Contains("停車") || remainingDistance >= StandbyBrakingDistance) { return false; }

            // 停車中は開始しない (停止位置範囲外で停車した場合に停車制御と制御待機を繰り返さないため)
            if (nowSpeed.IsZero()) { return false; }

            // 現在速度が停車パターンを越えたら開始
            if (PatternSpeed < nowSpeed) { return true; }

            // レバーサ中立速度未満で開始する場合は空気ブレーキのみのブレーキ曲線で判定 (開始時に中立にするため)
            BrakingCurveSet curve = (IsReverserNeutralEnable && nowSpeed < reverserNeutralSpeed) ? airBrakingCurve : brakingCurve;
            if (curve != null)
            {
                int maxNotch = trainSpec.ConstDeceleration.Length - 2;
                int minNotch = curve.FindNotch(0, 1, maxNotch, trainSpec.ConstDeceleration);
                int startNotch = (minNotch > 0) ? GetBrakingCurveStartNotch(curve, nowSpeed, minNotch, maxNotch) : 0;

                if (startNotch > 0 && curve.TryGetStoppingDistance(startNotch, nowSpeed, out float stoppingDistance))
                {
                    float startDistance = stoppingDistance + (nowSpeed / 3.6f) * GetBrakingCurveFreeRunningTime(nowSpeed);
                    return distance <= startDistance;
                }
            }

            return false;
        }

        /// <summary>
        /// 速度制御に使用する段数別減速度テーブル取得メソッド
        /// (レバーサ中立中は空気ブレーキのみの段数別減速度情報を使用する)
        /// </summary>
        /// <returns>段数別減速度テーブル (車両形式の情報が無ければnull)</returns>
        private DecelerationTable GetLimitDecelerationTable()
        {
            int maxNotch = trainSpec.ConstDeceleration.Length - 2;
            if (IsReverserNeutral && airBrakeDecelerationTable.HasNotch(trainSpec.CarModelName, carCount, maxNotch))
            {
                return airBrakeDecelerationTable;
            }
            return brakeDecelerationTable.HasNotch(trainSpec.CarModelName, carCount, maxNotch) ? brakeDecelerationTable : null;
        }

        /// <summary>
        /// 速度制御の目標速度取得メソッド (勾配に応じて制限速度より低くする)
        /// </summary>
        /// <param name="limitSpeed">制限速度[km/h]</param>
        /// <returns>目標速度[km/h]</returns>
        private float GetLimitTargetSpeed(float limitSpeed)
        {
            float target = limitSpeed - (0.2f + Math.Max(-0.1f, Math.Min(2.0f, pitchAcceleration * 1.5f)));
            return Math.Max(0.0f, target);
        }

        /// <summary>
        /// 速度制御の段数の範囲取得メソッド
        /// </summary>
        /// <param name="table">段数別減速度テーブル</param>
        /// <param name="minNotch">減速度情報のある最も弱い段数</param>
        /// <param name="maxNotch">常用最大段数</param>
        /// <returns>取得できればtrue</returns>
        private bool TryGetLimitNotchRange(DecelerationTable table, out int minNotch, out int maxNotch)
        {
            maxNotch = trainSpec.ConstDeceleration.Length - 2;
            for (minNotch = 1; minNotch <= maxNotch; minNotch++)
            {
                if (trainSpec.ConstDeceleration[minNotch] > 0.0f && table.HasNotch(trainSpec.CarModelName, carCount, minNotch)) { return true; }
            }
            return false;
        }

        /// <summary>
        /// 速度制御開始判定メソッド
        /// </summary>
        /// <param name="speed">現在速度[km/h]</param>
        /// <returns>速度制御を開始する場合はtrue</returns>
        /// <remarks>
        /// 現在速度が速度制限パターンを越えたら開始する。
        /// 段数別減速度情報があれば、超過量に応じた開始段数で目標速度まで減速する距離
        /// (空走距離を含む)に達した場合も開始する(どちらか早い方)。
        /// </remarks>
        private bool IsSpeedControlStart(float speed)
        {
            if (!IsTASCSpeedControlEnable) { return false; }

            // 現在速度が速度制限パターンを越えたら開始
            if ((int)LimitPatternSpeed < (int)speed) { return true; }

            // 中立判定速度未満で開始する場合は空気ブレーキのみの情報で判定 (開始時に中立にするため)
            int maxService = trainSpec.ConstDeceleration.Length - 2;
            bool isAir = IsReverserNeutralEnable && speed < reverserNeutralSpeed
                && airBrakeDecelerationTable.HasNotch(trainSpec.CarModelName, carCount, maxService);
            DecelerationTable table = isAir ? airBrakeDecelerationTable : GetLimitDecelerationTable();
            if (table == null || !TryGetLimitNotchRange(table, out int minNotch, out int maxNotch)) { return false; }

            // 前方に低い制限速度が無い(目標が現在の制限速度)場合は、制限速度+0.5km/hを超えたら開始
            if (targetLimitDistance <= 0.0f) { return targetLimitSpeed + 0.5f < speed; }

            // 目標速度を下回っている、または上り勾配で制限速度付近なら開始しない
            float target = GetLimitTargetSpeed(targetLimitSpeed);
            if (speed < target || (targetLimitSpeed + 1.0f > speed && pitchAcceleration < 0.0f)) { return false; }

            // 超過量に応じた開始段数 (下り勾配では1段強める)
            float over = speed - targetLimitSpeed;
            int startNotch = (over > 20.0f) ? 5 : (over > 10.0f) ? 4 : (over > 5.0f) ? 3 : 2;
            if (pitchAcceleration > 0.5f) { startNotch++; }
            startNotch = Math.Max(minNotch, Math.Min(maxNotch, startNotch));

            if (!table.TryGetDistance(trainSpec.CarModelName, carCount, startNotch, speed, target, pitchAcceleration, out float distance)) { return false; }

            float freeRunningTime = isAir ? reverserNeutralFreeRunningTime : GetBrakingCurveFreeRunningTime(speed);
            return targetLimitDistance - limitControlMarginDistance <= distance + (speed / 3.6f) * freeRunningTime;
        }

        /// <summary>
        /// 速度制御の段数演算メソッド
        /// (目標地点までに目標速度へ減速できる最も弱い段数を選択する)
        /// </summary>
        /// <param name="speed">現在速度[km/h]</param>
        /// <returns>段数 (解除する場合は0)</returns>
        /// <remarks>
        /// 最も弱い段数でも余裕距離以上の余裕があれば解除し、どの段数でも減速できなければ常用最大段数とする。
        /// 目標地点を過ぎている(制限速度を超過している)場合は、制限速度+5km/hを超えていれば常用最大段数、それ以外は3段とする。
        /// 段数を変更した後は保持時間が経過するまで変更しない。
        /// 段数を上げた後のブレーキ立ち上がり中は段数を下げず(解除もしない)、下げる場合は必要な減速距離に余裕がある段数までとする。
        /// </remarks>
        private int CalcLimitControlNotch(float speed)
        {
            DecelerationTable table = GetLimitDecelerationTable();
            float target = GetLimitTargetSpeed(targetLimitSpeed);
            if (table == null || !TryGetLimitNotchRange(table, out int minNotch, out int maxNotch)) { return 0; }

            // 目標速度を下回ったら解除
            if (speed < target) { return 0; }

            // 段数変更後は保持時間が経過するまで変更しない
            DateTime now = DateTime.UtcNow;
            if (limitControlNotch > 0 && limitControlNotchHoldDeadline.HasValue && now < limitControlNotchHoldDeadline.Value)
            {
                return limitControlNotch;
            }

            int notch = maxNotch;
            float distance = targetLimitDistance - limitControlMarginDistance;
            if (distance <= 0.0f)
            {
                // 目標地点を過ぎている場合
                notch = (speed > targetLimitSpeed + 5.0f) ? maxNotch : Math.Max(minNotch, Math.Min(maxNotch, 3));
            }
            else
            {
                // 各段数で目標速度まで減速するのに必要な距離 (段数を上げた直後は、ブレーキが効き始めるまでの空走距離を加える)
                var requiredDistances = new List<KeyValuePair<int, float>>();
                for (int i = minNotch; i <= maxNotch; i++)
                {
                    if (!table.TryGetDistance(trainSpec.CarModelName, carCount, i, speed, target, pitchAcceleration, out float required)) { continue; }
                    requiredDistances.Add(new KeyValuePair<int, float>(i, required + (speed / 3.6f) * limitFreeRunningRemain));
                }

                // 目標地点までに目標速度へ減速できる最も弱い段数 (該当が無ければ常用最大段数)
                foreach (var pair in requiredDistances)
                {
                    if (distance <= pair.Value) { continue; }

                    notch = pair.Key;

                    // 最も弱い段数でも十分に余裕があれば解除 (既に制動中でなければ空走距離も余裕に含める)
                    float releaseDistance = limitControlReleaseDistance
                        + ((limitControlNotch == 0 && table == brakeDecelerationTable) ? (speed / 3.6f) * GetBrakingCurveFreeRunningTime(speed) : 0.0f);
                    if (pair.Key == minNotch && distance - pair.Value > releaseDistance) { notch = 0; }
                    break;
                }

                // 段数を下げる場合
                if (limitControlNotch > 0 && notch < limitControlNotch)
                {
                    if (limitBrakeBuildUpDeadline.HasValue && now < limitBrakeBuildUpDeadline.Value)
                    {
                        // ブレーキ立ち上がり中は段数を下げない
                        notch = limitControlNotch;
                    }
                    else if (notch > 0)
                    {
                        // 必要な減速距離に余裕がある段数まで下げる (該当が無ければ現在の段数を維持)
                        int downNotch = limitControlNotch;
                        foreach (var pair in requiredDistances)
                        {
                            if (pair.Key >= limitControlNotch) { break; }
                            if (distance > pair.Value * (1.0f + limitNotchDownMarginRate))
                            {
                                downNotch = pair.Key;
                                break;
                            }
                        }
                        notch = downNotch;
                    }
                }
            }

            if (notch != limitControlNotch)
            {
                // 段数を上げたらブレーキが効き始めるまでの空走時間と、ブレーキ立ち上がり中の終了時刻を設定
                if (notch > limitControlNotch)
                {
                    float freeRunningTime = (table == airBrakeDecelerationTable) ? reverserNeutralFreeRunningTime : trainSpec.BrakingCurveFreeRunningTime;
                    limitFreeRunningRemain = freeRunningTime;
                    limitBrakeBuildUpDeadline = now.AddSeconds(freeRunningTime * limitBrakeBuildUpRate);
                }
                limitControlNotchHoldDeadline = now.AddSeconds(limitControlNotchHoldTime);
                limitControlNotch = notch;
            }
            return notch;
        }

        /// <summary>
        /// 速度制御の段数保持解除メソッド
        /// </summary>
        private void ResetLimitControlNotch()
        {
            limitControlNotch = 0;
            limitControlNotchHoldDeadline = null;
            limitFreeRunningRemain = 0.0f;
            limitBrakeBuildUpDeadline = null;
        }

        /// <summary>
        /// 抑速段数更新メソッド
        /// (抑速段の減速度と勾配による加速度・目標速度を比較して段数とブレーキを選択する)
        /// </summary>
        /// <param name="speed">現在速度[km/h]</param>
        /// <remarks>
        /// 目標速度は速度制限パターン(現在の制限速度と前方の制限速度までの減速パターンの低い方)とする。
        /// 抑速段数は変更後に保持時間が経過するまで変更しない。ブレーキは毎周期更新する。
        /// 抑速段の減速度情報が無い車両形式は抑速1段を出力する。
        /// </remarks>
        private void UpdateSuppressNotch(float speed)
        {
            suppressTargetSpeed = LimitPatternSpeed;

            // 抑速段の減速度情報が無い車両形式は抑速1段
            if (!TryGetSuppressDeceleration(-1, speed, out _))
            {
                SuppressNotch = -1;
                suppressBrakeNotch = 0.0f;
                return;
            }

            // 抑速段数 (変更後は保持時間が経過するまで変更しない)
            DateTime now = DateTime.UtcNow;
            if (!suppressNotchHoldDeadline.HasValue || now >= suppressNotchHoldDeadline.Value)
            {
                int notch = IsSMEEBrake ? CalcSuppressNotchSMEE(speed) : CalcSuppressNotchECB(speed);
                if (notch != SuppressNotch)
                {
                    suppressNotchHoldDeadline = now.AddSeconds(suppressNotchHoldTime);
                    SuppressNotch = notch;
                }
            }

            // ブレーキ
            suppressBrakeNotch = IsSMEEBrake ? CalcSuppressBrakeSMEE(speed) : CalcSuppressBrakeECB(speed);
        }

        /// <summary>
        /// 抑速段数演算メソッド (電磁直通ブレーキ車)
        /// (勾配による加速度を下回る最も強い段数を選択し、速度はブレーキで調整する)
        /// </summary>
        /// <param name="speed">現在速度[km/h]</param>
        /// <returns>抑速段数 (抑速しない場合は0)</returns>
        private int CalcSuppressNotchSMEE(float speed)
        {
            float target = suppressTargetSpeed;
            float pitch = pitchAcceleration;

            // 目標速度を十分に下回ったら、または下り勾配でなければ抑速しない
            if (target - 2.3f - pitch * 2.3f > speed || pitch < 0.01f) { return 0; }

            // 抑速開始は目標速度に近づいたら
            if (SuppressNotch == 0 && !(target - 0.5f - pitch * 2.3f < speed && pitch > 0.1f)) { return 0; }

            // 勾配による加速度を下回る最も強い段数 (該当が無い、または低速時は抑速1段)
            if (speed > 30.0f || SuppressNotch != 0)
            {
                for (int i = -3; i <= -1; i++)
                {
                    if (TryGetSuppressDeceleration(i, speed, out float deceleration) && deceleration < pitch) { return i; }
                }
            }
            return -1;
        }

        /// <summary>
        /// 抑速ブレーキ段数演算メソッド (電磁直通ブレーキ車)
        /// (目標速度を超えた分に比例した段数(端数あり)のブレーキで速度を調整する)
        /// </summary>
        /// <param name="speed">現在速度[km/h]</param>
        /// <returns>ブレーキ段数 (端数あり、ブレーキなしは0)</returns>
        private float CalcSuppressBrakeSMEE(float speed)
        {
            float target = suppressTargetSpeed;
            float pitch = pitchAcceleration;
            float brake = suppressBrakeNotch;

            if (SuppressNotch == 0) { return 0.0f; }

            // 目標速度に近づいたらブレーキ開始
            if (brake <= 0.0f && target - 0.5f - pitch * 0.5f < speed) { brake = 1.0f; }
            if (brake <= 0.0f) { return 0.0f; }

            // 目標速度を十分に下回ったら、または下り勾配でなければブレーキ解除
            if (target - 1.1f - pitch * 2.3f > speed || pitch < 0.01f) { return 0.0f; }

            // 目標速度を超えた分に比例した段数 (最大8段、最小0.6段)
            float add = Math.Min(8.0f, 2.0f + speed - target);
            if (add <= 0.0f) { return 0.0f; }
            return Math.Max(0.6f, add);
        }

        /// <summary>
        /// 抑速段数演算メソッド (ツーハンドル車)
        /// (勾配による加速度を上回る段数を選択する)
        /// </summary>
        /// <param name="speed">現在速度[km/h]</param>
        /// <returns>抑速段数 (抑速しない場合は0)</returns>
        /// <remarks>
        /// 開始時は勾配による加速度を上回り、かつ差が余裕未満の段数を抑速1から順に選択する。
        /// 抑速中(および開始時に該当が無い場合)は、勾配による加速度を上回る最も弱い段数を選択し、
        /// 抑速3段でも上回らない場合は抑速3段とする(B1を併用)。
        /// </remarks>
        private int CalcSuppressNotchECB(float speed)
        {
            float target = suppressTargetSpeed;
            float pitch = pitchAcceleration;

            // 目標速度を十分に下回ったら、または下り勾配でなければ抑速しない
            if (target - 1.1f - pitch * 2.3f > speed || pitch < 0.01f) { return 0; }

            // 開始時は目標速度に近づいたら、減速度が勾配による加速度に近い段数を選択
            if (SuppressNotch == 0)
            {
                if (!(target - 0.1f - pitch * 2.3f < speed && pitch > 0.1f)) { return 0; }

                for (int i = -1; i >= -3; i--)
                {
                    if (TryGetSuppressDeceleration(i, speed, out float deceleration)
                        && deceleration > pitch && deceleration - suppressStartMargin < pitch)
                    {
                        return i;
                    }
                }
            }

            // 勾配による加速度を上回る最も弱い段数 (該当が無い場合は抑速3段)
            for (int i = -1; i >= -3; i--)
            {
                if (TryGetSuppressDeceleration(i, speed, out float deceleration) && deceleration > pitch) { return i; }
            }
            return -3;
        }

        /// <summary>
        /// 抑速ブレーキ段数演算メソッド (ツーハンドル車)
        /// (抑速3段でも不足する場合はB1を併用し、目標速度付近で加速していればB2とする)
        /// </summary>
        /// <param name="speed">現在速度[km/h]</param>
        /// <returns>ブレーキ段数 (ブレーキなしは0)</returns>
        private float CalcSuppressBrakeECB(float speed)
        {
            float target = suppressTargetSpeed;
            float pitch = pitchAcceleration;
            float brake = suppressBrakeNotch;

            if (SuppressNotch == 0) { return 0.0f; }

            // 抑速3段でも勾配による加速度を上回らない場合はB1を併用
            if (brake <= 0.0f)
            {
                bool isShortage = SuppressNotch == -3
                    && TryGetSuppressDeceleration(-3, speed, out float deceleration) && deceleration <= pitch;
                return isShortage ? 1.0f : 0.0f;
            }

            // 目標速度を十分に下回ったら、または下り勾配でなければブレーキ解除
            if (target - 1.1f - pitch * 2.3f > speed || pitch < 0.01f) { return 0.0f; }

            // B1中は目標速度付近で加速していればB2、B2中は目標速度を下回ればB1
            if (brake < 2.0f) { return (target - 0.5f < speed && currentAcceleration > 0.0f) ? 2.0f : 1.0f; }
            return (target - 1.5f > speed) ? 1.0f : 2.0f;
        }

        /// <summary>
        /// 抑速段の減速度取得メソッド
        /// </summary>
        /// <param name="notch">抑速段数 (-1〜-3)</param>
        /// <param name="speed">現在速度[km/h]</param>
        /// <param name="deceleration">減速度[km/h/s] (速度の範囲外は端の値)</param>
        /// <returns>取得できればtrue (車両形式・段数の情報が無ければfalse)</returns>
        private bool TryGetSuppressDeceleration(int notch, float speed, out float deceleration)
        {
            return suppressDecelerationTable.TryGetDeceleration(trainSpec.CarModelName, carCount, notch, speed, out deceleration);
        }

        /// <summary>
        /// 抑速段数解除メソッド
        /// </summary>
        private void ResetSuppressNotch()
        {
            SuppressNotch = 0;
            suppressBrakeNotch = 0.0f;
            suppressNotchHoldDeadline = null;
        }

        /// <summary>
        /// レバーサ中立更新メソッド
        /// (停車制御の開始時に低速ならレバーサを中立にし空気ブレーキのみで停車する。
        ///  高速から開始した停車制御は途中で低速になっても中立にせず、電制ありで停車する。
        ///  停車制御が終了したら前進へ戻す。電磁直通ブレーキ車のみ)
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <param name="speed">現在速度[km/h]</param>
        private void UpdateReverserNeutral(TrainState state, float speed)
        {
            bool isStopControl = (TASCPhase == TASCPhase.StopControl || TASCPhase == TASCPhase.StopControlReduction);
            bool isStopControlStarted = isStopControl && !wasStopControl;
            wasStopControl = isStopControl;
            bool isSpeedControl = (TASCPhase == TASCPhase.SpeedControl);
            bool isSpeedControlStarted = isSpeedControl && !wasSpeedControl;
            wasSpeedControl = isSpeedControl;

            if (!IsReverserNeutral)
            {
                // 停車制御の開始時に中立判定速度未満なら中立 (停止位置手前を走行中の場合のみ)
                bool isStopNeutral = isStopControlStarted && speed < reverserNeutralSpeed && state.nextStaDistance > 0.0f;

                // 速度制御の開始時に中立判定速度未満、または目標速度に近い低速なら中立 (空気ブレーキのみの段数別減速度情報がある場合のみ)
                bool isLimitNeutral = isSpeedControlStarted
                    && (speed < reverserNeutralSpeed || (speed - targetLimitSpeed < limitNeutralSpeedDifference && speed < limitNeutralSpeed))
                    && airBrakeDecelerationTable.HasNotch(trainSpec.CarModelName, carCount, trainSpec.ConstDeceleration.Length - 2);

                if (IsReverserNeutralEnable && (isStopNeutral || isLimitNeutral) && speed > 0.0f && state.Reverser == 1)
                {
                    IsReverserNeutral = true;
                    isReverserNeutralConfirmed = false;
                    reverserCommand = 0;

                    // 空気ブレーキのみのブレーキ曲線に切り替えるため、段数の保持を解除して直ちに判定し直す
                    brakingCurveNotchHoldDeadline = null;
                }
                return;
            }

            if (state.Reverser == 0)
            {
                // 中立になったことを確認
                isReverserNeutralConfirmed = true;
            }
            else if (isReverserNeutralConfirmed)
            {
                // 中立確認後に運転士がレバーサを操作した場合は解除 (以後はレバーサを操作しない)
                IsReverserNeutral = false;
                isReverserNeutralConfirmed = false;
                return;
            }

            // 停車制御・速度制御が終了したら(停車・停止位置範囲外で停車・解除など)前進へ戻す
            if (!isStopControl && !isSpeedControl) { ReleaseReverserNeutral(); }
        }

        /// <summary>
        /// レバーサ中立解除メソッド (TASCが中立にしている場合のみ前進へ戻す)
        /// </summary>
        private void ReleaseReverserNeutral()
        {
            if (!IsReverserNeutral) { return; }

            IsReverserNeutral = false;
            isReverserNeutralConfirmed = false;
            reverserCommand = 1;
        }

        /// <summary>
        /// ブレーキ曲線の段数保持解除メソッド
        /// </summary>
        private void ResetBrakingCurveNotch()
        {
            brakingCurveNotch = 0;
            brakingCurveNotchHoldDeadline = null;
            isFinalApproach = false;
        }

        /// <summary>
        /// 動作確認用ログ出力値取得メソッド (確認完了後は削除する)
        /// </summary>
        /// <returns>保持段, 判定方式</returns>
        public string GetTestLogText()
        {
            bool isStopControl = (TASCPhase == TASCPhase.StopControl || TASCPhase == TASCPhase.StopControlReduction);
            string method = !isStopControl ? "" : isFinalApproach ? "停止直前" : (brakingCurveOutputNotch > 0) ? "bin" : "演算式";

            return string.Join(",",
                (isStopControl && brakingCurveNotch > 0) ? brakingCurveNotch.ToString() : "",
                method);
        }

        /// <summary>
        /// TASC 停車パターン演算メソッド
        /// </summary>
        /// <param name="distance">停止位置までの残り距離[m]</param>
        /// <param name="deceleration">パターン減速度[km/h/s]</param>
        /// <returns>停車パターン速度[km/h]</returns>
        private float CalcTASCStoppingPattern(float distance, float deceleration)
        {
            // 停車パターン演算 (オフセット距離手前を目標にする)
            return CalcTASCPattern(distance - distanceOffset, deceleration);
        }

        /// <summary>
        /// TASC 停車軽減パターン演算メソッド
        /// </summary>
        /// <param name="distance">停止位置までの残り距離[m]</param>
        /// <param name="deceleration">パターン減速度[km/h/s]</param>
        /// <returns>停車軽減パターン速度[km/h]</returns>
        private float CalcTASCStoppingReductionPattern(float distance, float deceleration)
        {
            // 軽減パターン演算
            return CalcTASCPattern(distance, deceleration);
        }

        /// <summary>
        /// TASC 停止パターン演算メソッド (停車パターン・停車軽減パターン共通)
        /// </summary>
        /// <param name="distance">目標位置までの残り距離[m]</param>
        /// <param name="deceleration">パターン減速度[km/h/s]</param>
        /// <returns>パターン速度[km/h]</returns>
        private float CalcTASCPattern(float distance, float deceleration)
        {
            float dist = distance;
            float dec = deceleration;
            float time = trainSpec.FreeRunningTime;
            if (dist < 0.0f) { dist = 0.0f; }
            if (!GradientAverage.IsZero()) { dec += (GradientAverage / gradientCoefficient); }

            float v = (-2.0f * dec * time + (float)Math.Sqrt((float)Math.Pow(2.0f * dec * time, 2) - 4 * (-7.2 * dec * dist))) / 2;

            return v;
        }

        /// <summary>
        /// TASC 速度制限パターン演算メソッド
        /// </summary>
        /// <param name="limitSpeed">制限速度[km/h]</param>
        /// <param name="distance">制限速度までの残り距離[m]</param>
        /// <param name="deceleration">パターン減速度[km/h/s]</param>
        /// <returns>速度制限パターン速度[km/h]</returns>
        private float CalcTASCLimitSpeedPattern(float limitSpeed, float distance, float deceleration)
        {
            float dist = distance - distanceOffset;
            float dec = deceleration;
            float time = trainSpec.FreeRunningTime;
            if (dist < 0.0f) { dist = 0.0f; }
            if (!GradientAverage.IsZero()) { dec += (GradientAverage / gradientCoefficient); }

            // 速度制限パターン演算
            float v = -time * dec + (float)Math.Sqrt((float)Math.Pow(time, 2) * (float)Math.Pow(dec, 2) + (float)Math.Pow(limitSpeed, 2) + 7.2f * dec * dist);

            if (v < limitSpeed) { v = limitSpeed; }

            return v;
        }

        /// <summary>
        /// TASC 指定速度における指定距離までの減速度演算メソッド
        /// </summary>
        /// <param name="nowSpeed">現在速度[km/h]</param>
        /// <param name="targetSpeed">目標速度[km/h]</param>
        /// <param name="distance">距離[m]</param>
        /// <returns>減速度[km/h/s]</returns>
        private float CalcTASCDeceleration(float nowSpeed, float targetSpeed, float distance)
        {
            float b = 5.0f;
            float dist = distance;
            if (dist < 0.0f) { dist = 0.0f; }

            // 減速度演算
            b = (float)((Math.Pow(nowSpeed, 2) - Math.Pow(targetSpeed, 2)) / (7.2 * dist));
            if (!GradientAverage.IsZero()) { b -= (GradientAverage / gradientCoefficient); }

            if (nowSpeed.IsZero()) { b = 5.0f; }
            // 目標速度を下回っている場合(演算不能含む)は減速不要
            if (b < 0.0f || float.IsNaN(b)) { b = 0.0f; }
            if (b > 5.0f) { b = 5.0f; }

            return b;
        }

        /// <summary>
        /// TASC 指定速度における停止までの距離演算メソッド
        /// </summary>
        /// <param name="nowSpeed">現在速度[km/h]</param>
        /// <param name="deceleration">減速度[km/h/s]</param>
        /// <returns>停止までの距離[m]</returns>
        private float CalcTASCStoppingDistance(float nowSpeed, float deceleration)
        {
            if (!GradientAverage.IsZero()) { deceleration += (GradientAverage / gradientCoefficient); }

            // 停止距離演算
            float d = (float)(Math.Pow(nowSpeed, 2) / (7.2 * deceleration));

            if (nowSpeed.IsZero()) { d = 0.0f; }
            if (d < 0f) { d = 0.0f; }

            return d;
        }

        /// <summary>
        /// 現在位置から絶対位置までの区間における勾配平均値を計算するメソッド
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <param name="distance">現在位置の距離[m]</param>
        /// <param name="targetDistance">目標の絶対距離[m]</param>
        /// <param name="offset">距離オフセット[m]</param>
        /// <returns>指定区間の勾配平均値</returns>
        private float CalcAverageGradientToAbsolutePosition(TrainState state, float distance, float targetDistance, float offset)
        {
            float average = 0.0f;
            float startDist = Math.Max(distance, 0.0f);
            float endDist = targetDistance;

            try
            {
                // 上下方向・次駅が一致する勾配情報を取得
                var stationGradients = gradientList
                    .Where(s => IsDirectionMatch(s.Direction))
                    .Where(s => s.StationName == state.nextStaName)
                    .ToList();

                var gradientsInRange = stationGradients
                    .Where(s => s.Distance - offset >= endDist && s.Distance - offset <= startDist)
                    .Select(s => s.Gradient);

                // 一致したデータがあれば平均を計算
                if (gradientsInRange.Any())
                {
                    average = gradientsInRange.Average();
                }
                // 一致しない場合、最も近い勾配を取得
                else
                {
                    var gradientsNearlyRange = stationGradients
                        .Select(s => s.Distance - offset)
                        .ToList();

                    float closestStartDist = gradientsNearlyRange[CalcUtility.FindClosestIndex(gradientsNearlyRange, startDist)];
                    float closestEndDist = gradientsNearlyRange[CalcUtility.FindClosestIndex(gradientsNearlyRange, endDist)];

                    var gradients = stationGradients
                        .Where(s => s.Distance - offset >= closestStartDist && s.Distance - offset <= closestEndDist)
                        .Select(s => s.Gradient);

                    if (gradients.Any())
                    {
                        average = gradients.Average();
                    }
                }
            }
            catch
            {
                return average;
            }
            return average;
        }

        /// <summary>
        /// TASC 制限速度取得メソッド
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <param name="distance">距離[m]</param>
        /// <param name="offset">距離オフセット[m]</param>
        /// <param name="limitSpeed">制限速度[km/h]</param>
        /// <param name="limitDistance">制限速度までの距離[m]</param>
        private void GetTASCLimitSpeed(TrainState state, float distance, float offset, out float limitSpeed, out float limitDistance)
        {
            int backStaIndex = (state.nowStaIndex - 1 < 0) ? 0 : state.nowStaIndex - 1;
            int nowStaIndex = state.nowStaIndex;
            float systemSpeedLimit = (state.nextSpeedLimit < 0.0f) ? state.speedLimit : state.nextSpeedLimit;
            float systemSpeedLimitDistance = (state.nextSpeedLimit < 0.0f) ? 0.0f : state.nextSpeedLimitDistance;
            float dist = (distance < 0.0f) ? 0.0f : distance;
            float dataLimitSpeed = 120.0f;
            float dataLimitDistance = 0.0f;
            try
            {
                var str = speedLimitList
                    .Where(s => IsDirectionMatch(s.Direction))
                    .Where(s => s.BackStopPosName == state.stationList[backStaIndex].StopPosName || s.NextStopPosName == state.stationList[nowStaIndex].StopPosName)
                    .Where(s => (s.StartPos - offset) > dist && dist >= (s.EndPos - offset))
                    .FirstOrDefault();

                // 一致したデータがあれば取得
                if (str != null)
                {
                    dataLimitSpeed = str.Limit;
                    dataLimitDistance = (str.EndPos - offset) > 0.0f ? (str.EndPos - offset) : 0.0f;
                }

                // 最も低い制限速度を選択
                if (dataLimitSpeed < systemSpeedLimit)
                {
                    limitSpeed = dataLimitSpeed;
                    limitDistance = ((dist - dataLimitDistance) > 0.0f) ? (dist - dataLimitDistance) : 0.0f;
                }
                else
                {
                    limitSpeed = systemSpeedLimit;
                    limitDistance = systemSpeedLimitDistance;
                }
            }
            catch
            {
                limitSpeed = systemSpeedLimit;
                limitDistance = systemSpeedLimitDistance;
            }
        }

        /// <summary>
        /// TASC 保持中の速度制限更新メソッド
        /// </summary>
        /// <param name="state">列車の状態</param>
        private void UpdateHoldLimit(TrainState state)
        {
            // 前回からの移動距離を取得 (次駅が切り替わった時など取得できない場合は0m)
            float moveDistance = 0.0f;
            if (state.nextStaName == lastNextStaName)
            {
                moveDistance = lastNextStaDistance - state.nextStaDistance;
                if (moveDistance < -5.0f || moveDistance > 50.0f) { moveDistance = 0.0f; }
            }

            // 保持中の制限までの残り距離を更新
            foreach (HoldLimit holdLimit in holdLimitList)
            {
                holdLimit.Distance -= moveDistance;
            }

            // 現在の制限速度に反映された、または反映されないまま通過した場合は保持を解除
            holdLimitList.RemoveAll(s => state.speedLimit <= s.Limit || s.Distance < -holdLimitReleaseDistance);

            // 次の制限速度が到達前に、より遠方のより低い制限へ切り替わったら手前の制限を保持
            if (lastNextLimitSpeed >= 0.0f
                && lastNextLimitDistance > 0.0f
                && lastNextLimitSpeed < state.speedLimit
                && state.nextSpeedLimit >= 0.0f
                && state.nextSpeedLimit < lastNextLimitSpeed
                && state.nextSpeedLimitDistance > lastNextLimitDistance)
            {
                holdLimitList.Add(new HoldLimit
                {
                    Limit = lastNextLimitSpeed,
                    Distance = lastNextLimitDistance - moveDistance
                });
            }

            lastNextLimitSpeed = state.nextSpeedLimit;
            lastNextLimitDistance = state.nextSpeedLimitDistance;
            lastNextStaName = state.nextStaName;
            lastNextStaDistance = state.nextStaDistance;
        }

        /// <summary>
        /// TASC 保持中の速度制限初期化メソッド
        /// </summary>
        private void ClearHoldLimit()
        {
            holdLimitList.Clear();
            lastNextLimitSpeed = -1.0f;
            lastNextLimitDistance = 0.0f;
            lastNextStaName = "";
            lastNextStaDistance = 0.0f;
        }

        /// <summary>
        /// TASC 追加操作取得メソッド
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <param name="distance">距離[m]</param>
        /// <param name="offset">距離オフセット[m]</param>
        /// <returns>追加操作 (該当なしの場合はNone)</returns>
        private TASCOperation GetTASCAdditionalOperation(TrainState state, float distance, float offset)
        {
            float dist = distance;
            TASCOperation operation = TASCOperation.None;
            if (dist < 0.0f) { dist = 0.0f; }
            try
            {
                var str = operationList
                    .Where(s => IsDirectionMatch(s.Direction))
                    .Where(s => s.StationName == state.nextStaName)
                    .Where(s => (s.StartPos - offset) > dist && dist >= (s.EndPos - offset))
                    .Select(s => s.AdditionalOperation);

                // 一致したデータがあれば取得
                if (str != null && str.Any()) { operation = str.FirstOrDefault(); }
            }
            catch
            {
                return operation;
            }
            return operation;
        }

        /// <summary>
        /// ATO 最高速度取得メソッド
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <param name="distance">距離[m]</param>
        /// <param name="offset">距離オフセット[m]</param>
        /// <returns>ATO最高速度[km/h]</returns>
        private float GetATOMaxSpeed(TrainState state, float distance, float offset)
        {
            float atoPatternOffset = (ATOPatternMode == ATOPatternMode.Slow) ? -10.0f : 0.0f;
            float speedLimit = (state.nextSpeedLimit < 0.0f) ? state.speedLimit : state.nextSpeedLimit;
            float maxSpeed = speedLimit;
            string trainClass = state.Class;
            float dist = distance;
            if (dist < 0.0f) { dist = 0.0f; }
            try
            {
                var str = maxSpeedList
                    .Where(s => IsDirectionMatch(s.Direction))
                    .Where(s => s.StationName == state.nextStaName)
                    .Where(s => s.Class.Contains(trainClass) || s.Class.Contains("その他"))
                    .Where(s => (s.StartPos - offset) > dist && dist >= (s.EndPos - offset))
                    .Select(s => s.MaxSpeed);

                // 一致したデータがあれば取得
                if (str != null && str.Any()) { maxSpeed = str.FirstOrDefault(); }

                // ATOモード判定
                if (ATOPatternMode == ATOPatternMode.Recovery)
                {
                    maxSpeed = 110.0f;
                }
                else
                {
                    maxSpeed = maxSpeed + atoPatternOffset;
                }

                // 制限速度と最高速度の低い方を選択
                if (speedLimit < maxSpeed) { maxSpeed = speedLimit; }
            }
            catch
            {
                return maxSpeed;
            }
            return maxSpeed;
        }

        /// <summary>
        /// ATO 力行ノッチ取得メソッド
        /// </summary>
        /// <param name="maxSpeed">ATO最高速度[km/h]</param>
        /// <returns>力行ノッチ</returns>
        private int GetATONotch(float maxSpeed)
        {
            if (maxSpeed <= 15.0f) { return 2; }
            if (maxSpeed <= 35.0f) { return 3; }
            if (maxSpeed <= 55.0f) { return 4; }

            return 5;
        }

        /// <summary>
        /// ATO 発車中判定解除メソッド
        /// </summary>
        private void EndATOStarting()
        {
            isATOStarting = false;
            atoStartDeadline = null;
        }

        /// <summary>
        /// ATO動作フェーズの遅延遷移予約メソッド
        /// </summary>
        /// <param name="seconds">遅延秒数[s]</param>
        private void ReserveATOPhaseReturn(float seconds)
        {
            atoPhaseReturnTime = DateTime.UtcNow.AddSeconds(seconds);
        }

        /// <summary>
        /// ATO動作フェーズを呼び出し元へ戻す (遅延実行)
        /// </summary>
        private void ReturnATOPhase()
        {
            atoPhaseReturnTime = null;

            // 遷移先が保存されていない場合は遷移しない
            if (!savedATOPhase.HasValue) { return; }

            ATOPhase = savedATOPhase.Value;
            savedATOPhase = null;
        }

        /// <summary>
        /// 勾配起動スイッチ解除メソッド (TrainCrewへの出力は呼び出し元がIsGradientStartを参照して行う)
        /// </summary>
        private void ReleaseGradientStart()
        {
            // 勾配起動未使用なら何もしない
            if (!IsGradientStart) { return; }

            IsGradientStart = false;
        }

        /// <summary>
        /// 上下方向取得メソッド
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <returns>上り, 下り (列車番号に数字が無い場合は判定不能)</returns>
        private TrainDirection GetDirection(TrainState state)
        {
            string number = Regex.Replace(state.diaName ?? "", @"[^0-9]", "");

            // 列車番号に数字が無い場合は判定不能 (Xmlデータを使用しない)
            if (number.Length == 0) { return TrainDirection.Unknown; }

            // 列車番号の末尾が偶数なら上り、奇数なら下り
            return CalcUtility.IsEven(number[number.Length - 1] - '0') ? TrainDirection.Up : TrainDirection.Down;
        }

        /// <summary>
        /// Xmlデータの上下方向が列車の上下方向と一致するか判定する
        /// </summary>
        /// <param name="direction">Xmlデータの上下方向</param>
        /// <returns>一致ならtrue (列車の上下方向が判定不能な場合は常にfalse)</returns>
        private bool IsDirectionMatch(TrainDirection direction)
        {
            return trainDirection != TrainDirection.Unknown && direction == trainDirection;
        }

        /// <summary>
        /// 停止位置オフセット取得メソッド
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <returns>停止位置オフセット[m]</returns>
        private float GetStopPositionOffset(TrainState state)
        {
            float offset = 0.0f;
            int carIndex = state.CarStates.Count - 1;
            try
            {
                var str = stopPositionOffsetList
                    .Where(s => IsDirectionMatch(s.Direction))
                    .Where(s => s.StationName == state.nextStaName)
                    .Where(s => carIndex >= 0 && carIndex < s.Offset.Count)
                    .Select(s => s.Offset[carIndex]);

                // 一致したデータがあれば取得
                if (str != null && str.Any() && state.nextStopType.Contains("停車"))
                {
                    offset = str.FirstOrDefault();
                }
            }
            catch
            {
                return offset;
            }
            return offset;
        }
    }
}
