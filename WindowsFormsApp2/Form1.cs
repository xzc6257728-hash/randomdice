using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace WindowsFormsApp2
{
    public partial class Form1 : Form
    {
        // ==========================================
        // 一、遊戲狀態與變數
        // ==========================================
        private enum GameState { Init, Rolling, PlayerTurn, AITurn, Reveal }
        private GameState currentState = GameState.Init;

        private readonly Random rng = new Random();
        private readonly int[] playerDice = new int[5];
        private readonly int[] aiDice = new int[5];

        private Label[] aiDiceLabels;
        private Label[] playerDiceLabels;

        private int currentQty = 0;
        private int currentFace = 0;
        private string lastBidder = "";
        private bool isCalledOne = false;
        private int playerWins = 0;
        private int aiWins = 0;
        private int rollTicks = 0;
        private bool isUpdatingControls = false;

        private readonly System.Windows.Forms.Timer rollTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer aiThinkTimer = new System.Windows.Forms.Timer();

        private static readonly string[] DiceSymbols = { "", "⚀", "⚁", "⚂", "⚃", "⚄", "⚅" };

        public Form1()
        {
            InitializeComponent();
            SetupControlsAndEvents();
            StartNewRound();
        }

        // 保留此空方法，讓 Form1.Designer.cs 第 229 行不會報錯
        private void button1_Click(object sender, EventArgs e)
        {
        }

        // ==========================================
        // 二、綁定你畫面上的控制項與事件
        // ==========================================
        private void SetupControlsAndEvents()
        {
            this.Text = "骰子吹牛對戰系統 — 二項機率模型與多性格 AI";

            // 依畫面由左到右的實際位置配對骰子 Label
            aiDiceLabels = new Label[] { label3, label4, label6, label5, label7 };
            playerDiceLabels = new Label[] { label10, label11, label12, label13, label14 };

            int aiStartY = label3.Top;
            int playerStartY = label10.Top;
            for (int i = 0; i < 5; i++)
            {
                FormatDiceLabel(aiDiceLabels[i], 20 + i * 56, aiStartY);
                FormatDiceLabel(playerDiceLabels[i], 20 + i * 56, playerStartY);
            }

            // 頂部：戰績、AI 性格選單、齋局勾選、規則標籤
            label1.Font = new Font("微軟正黑體", 10.5F, FontStyle.Bold);
            label1.Text = "戰績｜玩家 0 : 0 AI";

            comboBox1.DropDownStyle = ComboBoxStyle.DropDownList;
            comboBox1.Items.Clear();
            foreach (var p in LiarDiceEngine.Profiles)
            {
                comboBox1.Items.Add(p.Name);
            }
            comboBox1.SelectedIndex = 1;
            comboBox1.SelectedIndexChanged += (s, e) =>
                UpdateAIThoughtPanel("已切換 AI 性格為：" + GetSelectedProfile().Name);

            checkBox1.Text = "開局直接齋局 (1點無效)";
            checkBox1.CheckedChanged += (s, e) => UpdateRuleBadge();

            label2.Font = new Font("微軟正黑體", 9.5F, FontStyle.Bold);
            label2.Padding = new Padding(4, 2, 4, 2);

            // 中間：目前喊價 (label9 在上) 與結果提示 (label8 在下)
            label9.Font = new Font("微軟正黑體", 14F, FontStyle.Bold);
            label9.ForeColor = Color.FromArgb(30, 58, 138);
            label9.Text = "尚無喊價（由玩家先手）";

            label8.Font = new Font("微軟正黑體", 10F, FontStyle.Bold);
            label8.ForeColor = Color.DarkGreen;
            label8.Text = "提示：粉紅底＝命中點數，金黃底＝萬能 1 點";

            // 底部操作區
            numericUpDown1.Minimum = 1;
            numericUpDown1.Maximum = 10;
            numericUpDown1.Value = 2;
            numericUpDown1.ReadOnly = true;
            numericUpDown1.TextAlign = HorizontalAlignment.Right;
            numericUpDown1.ValueChanged += (s, e) =>
            {
                if (!isUpdatingControls) RefreshFaceDropdown();
            };

            comboBox2.DropDownStyle = ComboBoxStyle.DropDownList;

            button1.Text = "確定喊價";
            button1.BackColor = Color.FromArgb(37, 99, 235);
            button1.ForeColor = Color.White;
            button1.FlatStyle = FlatStyle.Flat;
            button1.Click += BtnBid_Click;

            button2.Text = "開盅抓吹牛！";
            button2.Width = Math.Max(button2.Width, 105);
            button2.BackColor = Color.FromArgb(220, 38, 38);
            button2.ForeColor = Color.White;
            button2.FlatStyle = FlatStyle.Flat;
            button2.Click += BtnChallenge_Click;

            button3.Text = "開始新一局（重新搖骰）";
            button3.Width = Math.Max(button3.Width, 180);
            button3.Click += (s, e) => StartNewRound();

            // 右側：上帝視角、AI 思維面板、紀錄、模擬測試按鈕
            checkBox2.Text = "開啟上帝視角 / AI 思維";
            checkBox2.ForeColor = Color.FromArgb(124, 58, 237);
            checkBox2.CheckedChanged += CheckBox2_CheckedChanged;

            textBox1.Multiline = true;
            textBox1.ReadOnly = true;
            textBox1.ScrollBars = ScrollBars.Vertical;
            textBox1.BackColor = Color.FromArgb(245, 243, 255);
            textBox1.Text = "（勾選上方上帝視角，可即時看 AI 手牌與機率計算）";

            button4.Text = "執行 1,000 場 AI 實測";
            button4.Width = Math.Max(button4.Width, listBox1.Width);
            button4.BackColor = Color.FromArgb(15, 118, 110);
            button4.ForeColor = Color.White;
            button4.FlatStyle = FlatStyle.Flat;
            button4.Click += BtnSimulate_Click;

            rollTimer.Interval = 60;
            rollTimer.Tick += RollTimer_Tick;

            aiThinkTimer.Interval = 800;
            aiThinkTimer.Tick += AIThinkTimer_Tick;

            this.FormClosed += (s, e) => { rollTimer.Stop(); aiThinkTimer.Stop(); };
        }

        private void FormatDiceLabel(Label lbl, int x, int y)
        {
            lbl.AutoSize = false;
            lbl.Location = new Point(x, y);
            lbl.Size = new Size(48, 48);
            lbl.BorderStyle = BorderStyle.FixedSingle;
            lbl.TextAlign = ContentAlignment.MiddleCenter;
            lbl.Font = new Font("Segoe UI Symbol", 24F, FontStyle.Regular);
            lbl.BackColor = Color.White;
        }

        private void RenderDice(Label lbl, int value, bool hidden, bool highlightMatch, bool highlightWild)
        {
            if (hidden)
            {
                lbl.Text = "?";
                lbl.Font = new Font("微軟正黑體", 18F, FontStyle.Bold);
                lbl.BackColor = Color.FromArgb(51, 65, 85);
                lbl.ForeColor = Color.White;
                return;
            }

            lbl.Font = new Font("Segoe UI Symbol", 24F, FontStyle.Regular);
            lbl.Text = DiceSymbols[value];

            if (highlightMatch)
                lbl.BackColor = Color.FromArgb(254, 202, 202);
            else if (highlightWild)
                lbl.BackColor = Color.FromArgb(254, 240, 138);
            else
                lbl.BackColor = Color.White;

            lbl.ForeColor = (value == 1 || value == 4) ? Color.Crimson : Color.FromArgb(30, 41, 59);
        }

        // ==========================================
        // 三、遊戲主流程與有限狀態機 (FSM)
        // ==========================================
        private void StartNewRound()
        {
            rollTimer.Stop();
            aiThinkTimer.Stop();

            currentState = GameState.Init;
            currentQty = 0;
            currentFace = 0;
            lastBidder = "";
            isCalledOne = false;
            rollTicks = 0;

            listBox1.Items.Clear();
            listBox1.Items.Add("=== 新回合開始，正在搖骰 ===");
            label9.Text = "搖骰中...";
            label8.ForeColor = Color.DarkGreen;
            label8.Text = "提示：粉紅底＝命中點數，金黃底＝萬能 1 點";

            SetPlayerControlsEnabled(false);
            UpdateRuleBadge();

            currentState = GameState.Rolling;
            rollTimer.Start();
        }

        private void RollTimer_Tick(object sender, EventArgs e)
        {
            rollTicks++;
            bool hideAI = !checkBox2.Checked;

            for (int i = 0; i < 5; i++)
            {
                playerDice[i] = rng.Next(1, 7);
                aiDice[i] = rng.Next(1, 7);
                RenderDice(playerDiceLabels[i], playerDice[i], false, false, false);
                RenderDice(aiDiceLabels[i], aiDice[i], hideAI, false, false);
            }

            if (rollTicks >= 8)
            {
                rollTimer.Stop();
                Array.Sort(playerDice);
                Array.Sort(aiDice);

                for (int i = 0; i < 5; i++)
                {
                    RenderDice(playerDiceLabels[i], playerDice[i], false, false, false);
                    RenderDice(aiDiceLabels[i], aiDice[i], hideAI, false, false);
                }

                currentState = GameState.PlayerTurn;
                label9.Text = "請玩家率先喊價";
                UpdateBidConstraints();
                SetPlayerControlsEnabled(true);
                button2.Enabled = false;
                UpdateAIThoughtPanel("搖骰完成，等待玩家喊出第一口價。");
            }
        }

        private void BtnBid_Click(object sender, EventArgs e)
        {
            if (currentState != GameState.PlayerTurn || comboBox2.SelectedItem == null) return;

            int qty = (int)numericUpDown1.Value;
            int face = int.Parse(comboBox2.SelectedItem.ToString().Substring(0, 1));

            ApplyBid("玩家", qty, face);

            currentState = GameState.AITurn;
            SetPlayerControlsEnabled(false);
            label8.ForeColor = Color.DarkOrange;
            label8.Text = GetSelectedProfile().Name + " 正在計算機率思考中...";
            aiThinkTimer.Start();
        }

        private void BtnChallenge_Click(object sender, EventArgs e)
        {
            if (currentState != GameState.PlayerTurn || currentQty == 0) return;
            listBox1.Items.Add("▶ 玩家選擇【開盅抓吹牛】！");
            ResolveChallenge("玩家");
        }

        private void AIThinkTimer_Tick(object sender, EventArgs e)
        {
            aiThinkTimer.Stop();
            if (currentState != GameState.AITurn) return;

            AIProfile profile = GetSelectedProfile();
            bool isWildActive = !checkBox1.Checked && !isCalledOne;

            AIDecision decision = LiarDiceEngine.DecideAIMove(
                aiDice, 5, currentQty, currentFace, isWildActive, profile, rng);

            UpdateAIThoughtPanel(decision.ThoughtLog);

            if (decision.CallLiar)
            {
                listBox1.Items.Add($"▶ AI ({profile.Name}) 選擇【開盅抓吹牛】！");
                ResolveChallenge("AI");
            }
            else
            {
                ApplyBid("AI", decision.NextQty, decision.NextFace);
                label8.ForeColor = Color.DarkGreen;
                label8.Text = $"{profile.Name} 加碼了！輪到你喊價或抓吹牛";

                currentState = GameState.PlayerTurn;
                UpdateBidConstraints();
                SetPlayerControlsEnabled(true);

                if (currentQty == 10 && currentFace == 6)
                {
                    button1.Enabled = false;
                    label8.ForeColor = Color.Crimson;
                    label8.Text = "已達全場最大喊價 (10 個 6)，你必須開盅！";
                }
            }
        }

        private void ApplyBid(string bidder, int qty, int face)
        {
            currentQty = qty;
            currentFace = face;
            lastBidder = bidder;

            if (face == 1 && !isCalledOne)
            {
                isCalledOne = true;
                UpdateRuleBadge();
                listBox1.Items.Add("⚠ 有人喊了 1 點，本局轉為【齋局】！");
            }

            label9.Text = $"目前喊價：{qty} 個 {face}（{bidder}）";
            listBox1.Items.Add($"{bidder} 喊出：{qty} 個 {face} 點");
            listBox1.TopIndex = listBox1.Items.Count - 1;
        }

        private void ResolveChallenge(string challenger)
        {
            currentState = GameState.Reveal;
            SetPlayerControlsEnabled(false);

            bool wildAtReveal = !checkBox1.Checked && !isCalledOne && currentFace != 1;
            int totalMatches = 0;

            for (int i = 0; i < 5; i++)
            {
                bool pMatch = playerDice[i] == currentFace;
                bool pWild = !pMatch && wildAtReveal && playerDice[i] == 1;
                if (pMatch || pWild) totalMatches++;
                RenderDice(playerDiceLabels[i], playerDice[i], false, pMatch, pWild);

                bool aMatch = aiDice[i] == currentFace;
                bool aWild = !aMatch && wildAtReveal && aiDice[i] == 1;
                if (aMatch || aWild) totalMatches++;
                RenderDice(aiDiceLabels[i], aiDice[i], false, aMatch, aWild);
            }

            bool bidSucceeded = totalMatches >= currentQty;
            string winner = bidSucceeded ? lastBidder : challenger;

            if (winner == "玩家") playerWins++;
            else aiWins++;

            label1.Text = $"戰績｜玩家 {playerWins} : {aiWins} AI";

            string modeText = wildAtReveal ? "含萬能1點" : "齋局";
            string verdict = bidSucceeded
                ? $"結果：共 {totalMatches} 個 {currentFace}（{modeText}），喊價成立！{winner} 勝！"
                : $"結果：僅 {totalMatches} 個 {currentFace}（{modeText}），抓到吹牛！{winner} 勝！";

            label8.ForeColor = (winner == "玩家") ? Color.DarkBlue : Color.Crimson;
            label8.Text = verdict;
            listBox1.Items.Add("★ " + verdict);
            listBox1.TopIndex = listBox1.Items.Count - 1;
        }

        // ==========================================
        // 四、防呆限制與輔助更新
        // ==========================================
        private void UpdateBidConstraints()
        {
            isUpdatingControls = true;

            if (currentQty == 0)
            {
                numericUpDown1.Minimum = 1;
                numericUpDown1.Maximum = 10;
                numericUpDown1.Value = 2;
            }
            else
            {
                int minAllowedQty = (currentFace < 6) ? currentQty : Math.Min(10, currentQty + 1);
                numericUpDown1.Minimum = 1;
                numericUpDown1.Maximum = 10;
                numericUpDown1.Value = minAllowedQty;
                numericUpDown1.Minimum = minAllowedQty;
            }

            isUpdatingControls = false;
            RefreshFaceDropdown();
        }

        private void RefreshFaceDropdown()
        {
            comboBox2.Items.Clear();
            int selectedQty = (int)numericUpDown1.Value;
            int startFace = (currentQty > 0 && selectedQty == currentQty) ? currentFace + 1 : 1;

            for (int f = startFace; f <= 6; f++)
            {
                comboBox2.Items.Add($"{f} 點");
            }

            if (comboBox2.Items.Count > 0)
            {
                comboBox2.SelectedIndex = 0;
            }
        }

        private void SetPlayerControlsEnabled(bool enabled)
        {
            numericUpDown1.Enabled = enabled;
            comboBox2.Enabled = enabled;
            button1.Enabled = enabled;
            button2.Enabled = enabled && currentQty > 0;
        }

        private void UpdateRuleBadge()
        {
            if (checkBox1.Checked)
            {
                label2.Text = "規則：齋局（1點無效）";
                label2.BackColor = Color.FromArgb(254, 226, 226);
                label2.ForeColor = Color.FromArgb(153, 27, 27);
            }
            else if (isCalledOne)
            {
                label2.Text = "規則：齋局（已喊過1點）";
                label2.BackColor = Color.FromArgb(254, 243, 199);
                label2.ForeColor = Color.FromArgb(146, 64, 14);
            }
            else
            {
                label2.Text = "規則：飛局（1點萬能）";
                label2.BackColor = Color.FromArgb(220, 252, 231);
                label2.ForeColor = Color.FromArgb(22, 101, 52);
            }
        }

        private void CheckBox2_CheckedChanged(object sender, EventArgs e)
        {
            if (currentState != GameState.Reveal)
            {
                bool hideAI = !checkBox2.Checked;
                for (int i = 0; i < 5; i++)
                {
                    RenderDice(aiDiceLabels[i], aiDice[i], hideAI, false, false);
                }
            }

            if (checkBox2.Checked)
                UpdateAIThoughtPanel("上帝視角已開啟，可即時查看 AI 手牌與機率運算。");
            else
                textBox1.Text = "（已關閉上帝視角模式）";
        }

        private void UpdateAIThoughtPanel(string note)
        {
            if (!checkBox2.Checked) return;

            AIProfile p = GetSelectedProfile();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"[AI 性格] {p.Name}");
            sb.AppendLine($"抓吹牛門檻: < {p.CallThreshold:P0}");
            sb.AppendLine($"詐唬率: {p.BluffRate:P0}");
            sb.AppendLine($"[AI 手牌] {string.Join(", ", aiDice)}");
            sb.AppendLine("----------------------");
            sb.AppendLine(note);
            textBox1.Text = sb.ToString();
        }

        private AIProfile GetSelectedProfile()
        {
            int idx = comboBox1.SelectedIndex < 0 ? 1 : comboBox1.SelectedIndex;
            return LiarDiceEngine.Profiles[idx];
        }

        // ==========================================
        // 五、1,000 場 AI 性格自動對戰模擬
        // ==========================================
        private void BtnSimulate_Click(object sender, EventArgs e)
        {
            const int gamesPerMatchup = 1000;
            bool strict = checkBox1.Checked;
            var profiles = LiarDiceEngine.Profiles;

            StringBuilder report = new StringBuilder();
            report.AppendLine("【1,000 場 AI 性格自動對戰實測結果】");
            report.AppendLine($"規則：{(strict ? "全程齋局" : "標準飛局（喊1轉齋）")}");
            report.AppendLine("（每組對戰皆先後手各 500 局）\n");

            int[] totalWins = new int[profiles.Length];
            int[] totalGames = new int[profiles.Length];

            for (int i = 0; i < profiles.Length; i++)
            {
                for (int j = i + 1; j < profiles.Length; j++)
                {
                    int w1 = LiarDiceEngine.RunHeadlessSimulation(profiles[i], profiles[j], gamesPerMatchup, strict, rng);
                    int w2 = gamesPerMatchup - w1;
                    totalWins[i] += w1; totalGames[i] += gamesPerMatchup;
                    totalWins[j] += w2; totalGames[j] += gamesPerMatchup;

                    report.AppendLine($"■ {profiles[i].Name} vs {profiles[j].Name}");
                    report.AppendLine($"   {profiles[i].Name}：{w1} 勝 ({(double)w1 / gamesPerMatchup:P1})");
                    report.AppendLine($"   {profiles[j].Name}：{w2} 勝 ({(double)w2 / gamesPerMatchup:P1})\n");
                }
            }

            report.AppendLine("===== 綜合總勝率 =====");
            for (int i = 0; i < profiles.Length; i++)
            {
                double rate = (double)totalWins[i] / totalGames[i];
                report.AppendLine($"{profiles[i].Name}：{totalWins[i]} / {totalGames[i]} 勝（{rate:P2}）");
            }

            MessageBox.Show(report.ToString(), "AI 模擬數據（可放進報告）", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    // ==========================================
    // 六、核心演算法引擎：二項分佈與多性格 AI
    // ==========================================
    public class AIProfile
    {
        public string Name { get; set; }
        public double CallThreshold { get; set; }
        public double BluffRate { get; set; }
    }

    public class AIDecision
    {
        public bool CallLiar { get; set; }
        public int NextQty { get; set; }
        public int NextFace { get; set; }
        public string ThoughtLog { get; set; }
    }

    public static class LiarDiceEngine
    {
        public static readonly AIProfile[] Profiles = new AIProfile[]
        {
            new AIProfile { Name = "保守精算師", CallThreshold = 0.35, BluffRate = 0.05 },
            new AIProfile { Name = "酒吧老手",   CallThreshold = 0.22, BluffRate = 0.25 },
            new AIProfile { Name = "瘋狂賭徒",   CallThreshold = 0.12, BluffRate = 0.45 }
        };

        public static int CountMatches(int[] dice, int targetFace, bool wildActive)
        {
            int count = 0;
            bool allowWild = wildActive && targetFace != 1;
            foreach (int d in dice)
            {
                if (d == targetFace || (allowWild && d == 1)) count++;
            }
            return count;
        }

        private static double Combinations(int n, int k)
        {
            if (k < 0 || k > n) return 0;
            if (k == 0 || k == n) return 1;
            double result = 1.0;
            for (int i = 1; i <= k; i++)
            {
                result = result * (n - i + 1) / i;
            }
            return result;
        }

        public static double CalculateBidProbability(int totalTargetQty, int targetFace, int[] myDice, int unknownCount, bool wildActive)
        {
            bool allowWild = wildActive && targetFace != 1;
            int myMatches = CountMatches(myDice, targetFace, allowWild);
            int neededFromUnknown = totalTargetQty - myMatches;

            if (neededFromUnknown <= 0) return 1.0;
            if (neededFromUnknown > unknownCount) return 0.0;

            double p = allowWild ? (2.0 / 6.0) : (1.0 / 6.0);
            double prob = 0.0;
            for (int k = neededFromUnknown; k <= unknownCount; k++)
            {
                prob += Combinations(unknownCount, k) * Math.Pow(p, k) * Math.Pow(1.0 - p, unknownCount - k);
            }
            return prob;
        }

        public static AIDecision DecideAIMove(
            int[] aiDice, int unknownCount, int curQty, int curFace,
            bool wildActive, AIProfile profile, Random rng)
        {
            StringBuilder log = new StringBuilder();

            if (curQty == 0)
            {
                bool bluff = rng.NextDouble() < profile.BluffRate;
                int chosenFace = 2;
                int bestMatches = -1;

                for (int f = 2; f <= 6; f++)
                {
                    int m = CountMatches(aiDice, f, wildActive);
                    if (m > bestMatches) { bestMatches = m; chosenFace = f; }
                }

                if (bluff)
                {
                    chosenFace = rng.Next(2, 7);
                    int qty = rng.Next(2, 4);
                    return new AIDecision
                    {
                        CallLiar = false,
                        NextQty = qty,
                        NextFace = chosenFace,
                        ThoughtLog = $"開局發動詐唬！喊 {qty} 個 {chosenFace}。"
                    };
                }
                else
                {
                    int qty = Math.Max(2, Math.Min(4, bestMatches + 1));
                    return new AIDecision
                    {
                        CallLiar = false,
                        NextQty = qty,
                        NextFace = chosenFace,
                        ThoughtLog = $"手牌 {chosenFace} 點最多（共 {bestMatches} 顆），穩健開局喊 {qty} 個 {chosenFace}。"
                    };
                }
            }

            double curProb = CalculateBidProbability(curQty, curFace, aiDice, unknownCount, wildActive);
            bool allowWildNow = wildActive && curFace != 1;
            int myCurrentMatches = CountMatches(aiDice, curFace, allowWildNow);
            int needed = Math.Max(0, curQty - myCurrentMatches);

            log.AppendLine($"評估：{curQty} 個 {curFace}");
            log.AppendLine($"已有：{myCurrentMatches} 顆 | 需湊：{needed}/{unknownCount}");
            log.AppendLine($"成立機率：{curProb:P2}");

            if ((curQty == 10 && curFace == 6) || curProb < profile.CallThreshold)
            {
                log.AppendLine($"低於門檻 {profile.CallThreshold:P0} → 開盅抓吹牛！");
                return new AIDecision { CallLiar = true, ThoughtLog = log.ToString() };
            }

            var candidates = new List<Tuple<int, int, double>>();
            for (int f = curFace + 1; f <= 6; f++)
            {
                double p = CalculateBidProbability(curQty, f, aiDice, unknownCount, wildActive);
                candidates.Add(Tuple.Create(curQty, f, p));
            }
            if (curQty + 1 <= 10)
            {
                for (int f = 1; f <= 6; f++)
                {
                    double p = CalculateBidProbability(curQty + 1, f, aiDice, unknownCount, wildActive);
                    candidates.Add(Tuple.Create(curQty + 1, f, p));
                }
            }

            bool isBluffing = rng.NextDouble() < profile.BluffRate;
            Tuple<int, int, double> pick;

            if (isBluffing)
            {
                var bluffPool = candidates.Where(c => c.Item1 <= curQty + 1).OrderBy(c => c.Item3).Take(3).ToList();
                pick = bluffPool[rng.Next(bluffPool.Count)];
                log.AppendLine($"觸發詐唬！喊 {pick.Item1} 個 {pick.Item2}（機率 {pick.Item3:P1}）");
            }
            else
            {
                pick = candidates.OrderByDescending(c => c.Item3).ThenBy(c => c.Item1).First();
                log.AppendLine($"理性加碼：{pick.Item1} 個 {pick.Item2}（機率 {pick.Item3:P1}）");
            }

            return new AIDecision
            {
                CallLiar = false,
                NextQty = pick.Item1,
                NextFace = pick.Item2,
                ThoughtLog = log.ToString()
            };
        }

        public static int RunHeadlessSimulation(AIProfile p1, AIProfile p2, int games, bool strictMode, Random rng)
        {
            int p1Wins = 0;
            int[] d1 = new int[5];
            int[] d2 = new int[5];

            for (int g = 0; g < games; g++)
            {
                for (int i = 0; i < 5; i++) { d1[i] = rng.Next(1, 7); d2[i] = rng.Next(1, 7); }

                bool p1Turn = (g % 2 == 0);
                int curQty = 0, curFace = 0;
                bool calledOne = false;
                bool lastBidderIsP1 = p1Turn;

                while (true)
                {
                    bool wildActive = !strictMode && !calledOne;
                    AIProfile activeProfile = p1Turn ? p1 : p2;
                    int[] activeDice = p1Turn ? d1 : d2;

                    AIDecision move = DecideAIMove(activeDice, 5, curQty, curFace, wildActive, activeProfile, rng);

                    if (move.CallLiar)
                    {
                        bool wildReveal = !strictMode && !calledOne && curFace != 1;
                        int total = CountMatches(d1, curFace, wildReveal) + CountMatches(d2, curFace, wildReveal);
                        bool bidValid = total >= curQty;
                        bool p1Won = bidValid ? lastBidderIsP1 : p1Turn;
                        if (p1Won) p1Wins++;
                        break;
                    }
                    else
                    {
                        curQty = move.NextQty;
                        curFace = move.NextFace;
                        if (curFace == 1) calledOne = true;
                        lastBidderIsP1 = p1Turn;
                        p1Turn = !p1Turn;
                    }
                }
            }
            return p1Wins;
        }
    }
}