using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using TrainCrew;
using TrainCrewMonitor.Api;
using TrainCrewMonitor.Features.Tasc;

namespace TrainCrewMonitor.Features
{
    /// <summary>
    /// モニター表示機能クラス (車両情報・状態表示灯・TASC/ATO情報の表示)
    /// </summary>
    public sealed class MonitorDisplay
    {
        private readonly MainForm form;
        private readonly TASCCalculator calculator;
        private readonly StartButtonHook startButtonHook;

        /// <summary>
        /// 車両情報の最大表示両数
        /// </summary>
        private const int MaxCarCount = 6;

        private readonly Label[] labelCarDoor;
        private readonly Label[] labelCarModel;
        private readonly Label[] labelCarBCPress;
        private readonly Label[] labelCarAmpere;
        private readonly Label[] labelLamp;

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="client">TrainCrewAPI連携クラス</param>
        /// <param name="form">表示先のMainForm</param>
        /// <param name="calculator">TASC演算クラス</param>
        /// <param name="startButtonHook">ATO出発ボタン入力クラス</param>
        public MonitorDisplay(TrainCrewClient client, MainForm form, TASCCalculator calculator, StartButtonHook startButtonHook)
        {
            this.form = form;
            this.calculator = calculator;
            this.startButtonHook = startButtonHook;

            // 車両情報Labelを配列で保持
            labelCarDoor = new Label[MaxCarCount] { form.Label_Car1_Door, form.Label_Car2_Door, form.Label_Car3_Door, form.Label_Car4_Door, form.Label_Car5_Door, form.Label_Car6_Door };
            labelCarModel = new Label[MaxCarCount] { form.Label_Car1_Model, form.Label_Car2_Model, form.Label_Car3_Model, form.Label_Car4_Model, form.Label_Car5_Model, form.Label_Car6_Model };
            labelCarBCPress = new Label[MaxCarCount] { form.Label_Car1_BCPress, form.Label_Car2_BCPress, form.Label_Car3_BCPress, form.Label_Car4_BCPress, form.Label_Car5_BCPress, form.Label_Car6_BCPress };
            labelCarAmpere = new Label[MaxCarCount] { form.Label_Car1_Ampere, form.Label_Car2_Ampere, form.Label_Car3_Ampere, form.Label_Car4_Ampere, form.Label_Car5_Ampere, form.Label_Car6_Ampere };

            // 状態表示灯Labelを配列で保持
            labelLamp = new Label[] { form.Label_Lamp_Door, form.Label_Lamp_ATSNormal, form.Label_Lamp_ATSOperation, form.Label_Lamp_ATSRelease, form.Label_Lamp_ATOOperation, form.Label_Lamp_TASCOperation, form.Label_Lamp_TASCBrake, form.Label_Lamp_Regeneration, form.Label_Lamp_EB, form.Label_Lamp_EmergencyBrake, form.Label_Lamp_Overload };

            // 表示初期化
            ResetDisplay();

            // イベント設定
            client.DataUpdated += Client_DataUpdated;
            client.GameScreenChanged += Client_GameScreenChanged;
        }

        /// <summary>
        /// Client_DataUpdatedイベント (運転画面で車両・駅データが正常に取得できた周期のみ発生)
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void Client_DataUpdated(object sender, TrainCrewDataEventArgs e)
        {
            // 表示更新
            UpdateDisplay(e.Snapshot.TrainState);
        }

        /// <summary>
        /// Client_GameScreenChangedイベント
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void Client_GameScreenChanged(object sender, GameScreenChangedEventArgs e)
        {
            bool isMainGame = (e.NewScreen == GameScreen.MainGame || e.NewScreen == GameScreen.MainGame_Pause);

            // 表示初期化 (運転画面以外へ遷移した時のみ)
            if (!isMainGame) { ResetDisplay(); }
        }

        /// <summary>
        /// 表示更新メソッド (運転画面)
        /// </summary>
        /// <param name="state">列車の状態</param>
        private void UpdateDisplay(TrainState state)
        {
            form.SuspendLayout();

            // 次停車駅情報取得
            var nextStationIndex = FindNextStationIndex(state);


            // 列車番号
            form.Label_CarInfo_DiaName.Text = state.diaName;
            // 種別
            form.Label_CarInfo_Class.Text = state.Class;
            // 行先
            form.Label_CarInfo_BoundFor.Text = state.BoundFor;
            // 両数
            form.Label_CarInfo_CarLength.Text = $"{state.CarStates.Count}両";
            // 速度
            form.Label_CarInfo_Speed.Text = $"{state.Speed:F2}km/h";
            // MR圧
            form.Label_CarInfo_MRPress.Text = $"{state.MR_Press:F2}kPa";
            // 次駅
            form.Label_CarInfo_NextStation.Text = state.stationList[nextStationIndex].Name;
            // 逆転器
            if (calculator.IsTwoHandle)
            {
                form.Label_CarInfo_Reverser.Text = state.Reverser == 0 ? "中立" : state.Reverser == 1 ? "前進(B)" : state.Reverser == 2 ? "前進(抑速)" : "後進";
            }
            else
            {
                form.Label_CarInfo_Reverser.Text = state.Reverser == 0 ? "中立" : state.Reverser == 1 ? "前進" : "後進";
            }
            // 力行段
            form.Label_CarInfo_PNotch.Text = $"P{state.Pnotch}";
            // 制動段
            if (calculator.IsSMEEBrake)
            {
                form.Label_CarInfo_BNotch.Text = $"B-{state.Bnotch}kPa";
            }
            else
            {
                if (calculator.IsTwoHandle)
                {
                    form.Label_CarInfo_BNotch.Text = state.Bnotch >= 8 ? "非常" : "B" + state.Bnotch;
                }
                else
                {
                    form.Label_CarInfo_BNotch.Text = state.Bnotch >= 8 ? "非常" : state.Bnotch == 0 ? "B0" : state.Bnotch == 1 ? "抑速" : "B" + (state.Bnotch - 1);
                }
            }

            // 状態表示灯[●戸閉]
            SetLamp(form.Label_Lamp_Door, state.Lamps[PanelLamp.DoorClose], Color.Green, Color.White);
            // 状態表示灯[ATS正常]
            SetLamp(form.Label_Lamp_ATSNormal, state.Lamps[PanelLamp.ATS_Ready], Color.Green, Color.White);
            // 状態表示灯[ATS動作]
            SetLamp(form.Label_Lamp_ATSOperation, state.Lamps[PanelLamp.ATS_BrakeApply], Color.Red, Color.White);
            // 状態表示灯[ATS開放]
            SetLamp(form.Label_Lamp_ATSRelease, state.Lamps[PanelLamp.ATS_Open], Color.Orange, Color.Black);
            // 状態表示灯[ATO動作]
            SetLamp(form.Label_Lamp_ATOOperation, calculator.IsATOEnable, Color.Green, Color.White);
            // 状態表示灯[TASC動作]
            SetLamp(form.Label_Lamp_TASCOperation, calculator.IsTASCOperation, Color.Orange, Color.Black);
            // 状態表示灯[TASCブレーキ]
            SetLamp(form.Label_Lamp_TASCBrake, calculator.IsTASCBraking, Color.Orange, Color.Black);
            // 状態表示灯[回生]
            SetLamp(form.Label_Lamp_Regeneration, state.Lamps[PanelLamp.RegenerativeBrake], Color.Orange, Color.Black);
            // 状態表示灯[EB]
            SetLamp(form.Label_Lamp_EB, state.Lamps[PanelLamp.EB_Timer], Color.Red, Color.White);
            // 状態表示灯[非常ブレーキ]
            SetLamp(form.Label_Lamp_EmergencyBrake, state.Lamps[PanelLamp.EmagencyBrake], Color.Red, Color.White);
            // 状態表示灯[過負荷]
            SetLamp(form.Label_Lamp_Overload, state.Lamps[PanelLamp.Overload], Color.Red, Color.White);

            // ATS表示器[種別]
            form.Label_ATSLamp_Class.Text = state.ATS_Class.ToString();
            // ATS表示器[制限]
            if (state.ATS_Speed == "112")
            {
                form.Label_ATSLamp_Speed.Text = "110";
            }
            else if (state.ATS_Speed == "3000")
            {
                form.Label_ATSLamp_Speed.Text = "F";
            }
            else
            {
                form.Label_ATSLamp_Speed.Text = state.ATS_Speed.ToString();
            }
            // ATS表示器[状態]
            form.Label_ATSLamp_State.Text = state.ATS_State.ToString();

            // 車両情報の表示両数 (最大表示両数を超える車両は表示しない)
            int carCount = Math.Min(state.CarStates.Count, MaxCarCount);

            // 車両[●戸閉]
            InitializeLabelCarDoor();
            for (int i = 0; i < carCount; i++)
            {
                SetLamp(labelCarDoor[i], state.CarStates[i].DoorClose, Color.Green, Color.White);
            }
            // 車両[車種]
            InitializeLabelCarModel();
            for (int i = 0; i < carCount; i++)
            {
                labelCarModel[i].Text = state.CarStates[i].CarModel.ToString();
            }
            // 車両[BC圧力]
            InitializeLabelCarBCPress();
            for (int i = 0; i < carCount; i++)
            {
                labelCarBCPress[i].Text = $"{state.CarStates[i].BC_Press:F2}kPa";
            }
            // 車両[電流]
            InitializeLabelCarAmpere();
            for (int i = 0; i < carCount; i++)
            {
                labelCarAmpere[i].Text = $"{state.CarStates[i].Ampare:F2}A";
                if (state.CarStates[i].Ampare < 0.0f)
                {
                    labelCarAmpere[i].ForeColor = Color.Red;
                }
                else
                {
                    labelCarAmpere[i].ForeColor = Color.Black;
                }
            }

            // TASC情報[TASC 状態]
            form.Label_TASC_State.Text = calculator.TASCPhase.ToText();
            // TASC情報[TASC 停車P]
            if (state.Speed < 2.5f)
            {
                form.Label_TASC_Speed.Text = "0.00km/h";
            }
            else
            {
                form.Label_TASC_Speed.Text = $"{calculator.PatternSpeed:F2}km/h";
            }
            // TASC情報[TASC 制限P]
            form.Label_TASC_LimitSpeed.Text = $"{calculator.LimitPatternSpeed:F2}km/h";
            // TASC情報[TASC 減速度]
            if (state.Speed < 2.5f)
            {
                form.Label_TASC_Deceleration.Text = "0.00km/h/s";
            }
            else
            {
                form.Label_TASC_Deceleration.Text = $"{calculator.Deceleration:F2}km/h/s";
            }
            // TASC情報[TASC SAP圧]
            form.Label_TASC_SAPPressure.Text = $"{calculator.SAPPressure:F2}kPa";
            // TASC情報[TASC B段数]
            if (calculator.IsTwoHandle)
            {
                form.Label_TASC_Notch.Text = "B" + (calculator.TASCNotch == 0 ? 0 : -calculator.TASCNotch);
            }
            else
            {
                form.Label_TASC_Notch.Text = "B" + (calculator.TASCNotch == 0 ? 0 : -(calculator.TASCNotch + 1));
            }
            if (calculator.TASCNotch != 0)
            {
                form.Label_TASC_Notch.BackColor = Color.OrangeRed;
                form.Label_TASC_Notch.ForeColor = Color.White;
            }
            else
            {
                form.Label_TASC_Notch.BackColor = Color.White;
                form.Label_TASC_Notch.ForeColor = Color.Black;
            }
            // TASC情報[TASC 勾配値]
            form.Label_TASC_Gradient.Text = $"{calculator.GradientAverage:F2}‰";
            // TASC情報[TASC 開始距離]
            form.Label_TASC_Distance.Text = $"{calculator.StandbyBrakingDistance:F2}m";
            // TASC情報[ATO 状態]
            form.Label_ATO_State.Text = calculator.ATOPhase.ToText();
            // TASC情報[ATO P段数]
            form.Label_ATO_Notch.Text = "P" + (calculator.ATONotch == 0 ? 0 : calculator.ATONotch);
            if (calculator.ATONotch != 0)
            {
                form.Label_ATO_Notch.BackColor = Color.DodgerBlue;
                form.Label_ATO_Notch.ForeColor = Color.White;
            }
            else
            {
                form.Label_ATO_Notch.BackColor = Color.White;
                form.Label_ATO_Notch.ForeColor = Color.Black;
            }
            // ATO情報[ATO 出発ボタン]
            form.Label_ATO_LButton.BackColor = startButtonHook.IsLeftKeyPressed ? Color.Green : Color.White;
            form.Label_ATO_RButton.BackColor = startButtonHook.IsRightKeyPressed ? Color.Green : Color.White;
            form.Label_ATO_LButton.ForeColor = startButtonHook.IsLeftKeyPressed ? Color.White : Color.Black;
            form.Label_ATO_RButton.ForeColor = startButtonHook.IsRightKeyPressed ? Color.White : Color.Black;

            form.ResumeLayout();
        }

        /// <summary>
        /// 表示初期化メソッド (運転画面以外)
        /// </summary>
        private void ResetDisplay()
        {
            form.SuspendLayout();

            // 列車番号
            form.Label_CarInfo_DiaName.Text = "0000";
            // 種別
            form.Label_CarInfo_Class.Text = "普通";
            // 行先
            form.Label_CarInfo_BoundFor.Text = "館浜";
            // 両数
            form.Label_CarInfo_CarLength.Text = "4両";
            // 速度
            form.Label_CarInfo_Speed.Text = "0.00km/h";
            // MR圧
            form.Label_CarInfo_MRPress.Text = "0.00kPa";
            // 次停車駅
            form.Label_CarInfo_NextStation.Text = "館浜";
            // 逆転器
            form.Label_CarInfo_Reverser.Text = "前進";
            // 力行段
            form.Label_CarInfo_PNotch.Text = "P0";
            // 制動段
            form.Label_CarInfo_BNotch.Text = "B0";

            // 状態表示灯
            foreach (Label label in labelLamp)
            {
                SetLampOff(label);
            }

            // ATS表示器[種別]
            form.Label_ATSLamp_Class.Text = "普通";
            // ATS表示器[制限]
            form.Label_ATSLamp_Speed.Text = "110";
            // ATS表示器[状態]
            form.Label_ATSLamp_State.Text = "無表示";

            // 車両[●戸閉]
            InitializeLabelCarDoor();
            // 車両[車種]
            InitializeLabelCarModel();
            // 車両[BC圧力]
            InitializeLabelCarBCPress();
            // 車両[電流]
            InitializeLabelCarAmpere();

            // TASC情報[TASC 状態]
            form.Label_TASC_State.Text = "制動待機";
            // TASC情報[TASC 停車P]
            form.Label_TASC_Speed.Text = "0.00km/h";
            // TASC情報[TASC 制限P]
            form.Label_TASC_LimitSpeed.Text = "0.00km/h";
            // TASC情報[TASC 減速度]
            form.Label_TASC_Deceleration.Text = "0.00km/h/s";
            // TASC情報[TASC SAP圧]
            form.Label_TASC_SAPPressure.Text = "0.00kPa";
            // TASC情報[TASC B段数]
            form.Label_TASC_Notch.Text = "B0";
            form.Label_TASC_Notch.BackColor = Color.White;
            form.Label_TASC_Notch.ForeColor = Color.Black;
            // TASC情報[TASC 勾配値]
            form.Label_TASC_Gradient.Text = "0.00‰";
            // TASC情報[TASC 開始距離]
            form.Label_TASC_Distance.Text = "0.00m";
            // TASC情報[ATO 状態]
            form.Label_ATO_State.Text = "制動待機";
            // TASC情報[ATO P段数]
            form.Label_ATO_Notch.Text = "P0";
            form.Label_ATO_Notch.BackColor = Color.White;
            form.Label_ATO_Notch.ForeColor = Color.Black;
            // ATO情報[ATO 出発ボタン]
            form.Label_ATO_LButton.BackColor = Color.White;
            form.Label_ATO_RButton.BackColor = Color.White;
            form.Label_ATO_LButton.ForeColor = Color.Black;
            form.Label_ATO_RButton.ForeColor = Color.Black;

            form.ResumeLayout();
        }

        /// <summary>
        /// LabelCarDoor初期化メソッド
        /// </summary>
        private void InitializeLabelCarDoor()
        {
            foreach (Label label in labelCarDoor)
            {
                SetLampOff(label);
            }
        }
        /// <summary>
        /// LabelCarModel初期化メソッド
        /// </summary>
        private void InitializeLabelCarModel()
        {
            foreach (Label label in labelCarModel)
            {
                label.Text = "----";
            }
        }
        /// <summary>
        /// LabelCarBCPress初期化メソッド
        /// </summary>
        private void InitializeLabelCarBCPress()
        {
            foreach (Label label in labelCarBCPress)
            {
                label.Text = "0.00kPa";
            }
        }
        /// <summary>
        /// LabelCarAmpere初期化メソッド
        /// </summary>
        private void InitializeLabelCarAmpere()
        {
            foreach (Label label in labelCarAmpere)
            {
                label.Text = "0.00A";
                label.ForeColor = Color.Black;
            }
        }

        /// <summary>
        /// 次停車駅検索メソッド
        /// </summary>
        private int FindNextStationIndex(TrainState state)
        {
            int stationIndex = 0;

            for (int i = state.nowStaIndex; i < state.stationList.Count(); i++)
            {
                if (state.stationList[i].stopType == StopType.StopForPassenger)
                {
                    stationIndex = i;
                    break;
                }
            }
            return stationIndex;
        }

        /// <summary>
        /// 表示灯設定メソッド
        /// </summary>
        /// <param name="label">表示灯Label</param>
        /// <param name="isOn">点灯判定</param>
        /// <param name="onBackColor">点灯時の背景色</param>
        /// <param name="onForeColor">点灯時の文字色</param>
        private void SetLamp(Label label, bool isOn, Color onBackColor, Color onForeColor)
        {
            if (isOn)
            {
                label.BackColor = onBackColor;
                label.ForeColor = onForeColor;
            }
            else
            {
                SetLampOff(label);
            }
        }

        /// <summary>
        /// 表示灯消灯メソッド
        /// </summary>
        /// <param name="label">表示灯Label</param>
        private void SetLampOff(Label label)
        {
            label.BackColor = Color.White;
            label.ForeColor = Color.LightGray;
        }
    }
}
