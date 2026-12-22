using System;
using System.Collections.Generic;
using System.Linq;

namespace StardewValleyGuard.Core;

/// <summary>Kết quả của một vòng quan sát một farmhand.</summary>
public sealed class ObserveResult
{
    public List<Finding> Findings { get; } = new();
    /// <summary>Mức mới nếu người này vừa vượt lên mức cao hơn mức đã báo.</summary>
    public ScoreLevel? Escalated { get; set; }
    /// <summary>Hủy ngầm có vẻ không có tác dụng với người này (phần gian lận hiện lại ngay sau khi hủy): engine đã ngừng hủy với họ.</summary>
    public bool RevertIneffective { get; set; }
    /// <summary>Việc hủy vừa được lên lịch hoặc gộp trong vòng quan sát này (để ghi log kèm giờ dự kiến).</summary>
    public List<PlannedRevert> PlannedReverts { get; } = new();
}

/// <summary>
/// Điểm vào của Core: Quan sát → Sổ cái → Luật → Chấm điểm.
/// Phần phản ứng (ghi log, báo màn hình, kick) nằm ở lớp mod, không nằm ở đây.
/// Core không phụ thuộc game nên test được bằng chuỗi trạng thái dựng sẵn.
/// </summary>
public sealed class GuardEngine
{
    private readonly GuardOptions _o;
    private readonly WorldTracker _world;
    private readonly Dictionary<long, FarmerLedger> _ledgers = new();
    private readonly Dictionary<long, (SkillTracker skill, MovementTracker move)> _trackers = new();
    private readonly List<IRule> _rules = new();
    private readonly WalnutMonitor _walnuts;

    public Scorer Scorer { get; }

    private readonly Random _rng;
    private readonly List<PlannedRevert> _revertQueue = new();
    private readonly Dictionary<long, (int day, int count)> _revertCounts = new();
    private readonly Dictionary<(long, RevertKind), (long tick, int amount, bool big)> _lastRevert = new();
    private readonly Dictionary<(long, RevertKind, string, int), List<(long tick, int amount, double points)>> _pool = new();
    /// <summary>Người + loại hủy mà máy họ đã ghi đè lại phần vừa hủy: ngày game bị chặn. Hết ngày thì thử lại.</summary>
    private readonly Dictionary<(long, RevertKind), int> _overwritten = new();
    private readonly Dictionary<(long, RevertKind), int> _overwriteStreak = new();
    private int _curDay;
    public bool IsRevertBlocked(long id, RevertKind kind) => _overwritten.TryGetValue((id, kind), out var d) && d == _curDay;
    /// <summary>Gỡ chặn hủy cho một người (sau khi hoàn tác hay đặt lại).</summary>
    public void ClearRevertBlock(long id) { foreach (var k in _overwritten.Keys.Where(k => k.Item1 == id).ToList()) _overwritten.Remove(k); }

    public GuardEngine(GuardOptions options, Random? rng = null)
    {
        _o = options;
        _rng = rng ?? new Random();
        _world = new WorldTracker(options);
        Scorer = new Scorer(options);
        _walnuts = new WalnutMonitor(options);
        if (options.EnableMoneyCreationRule) _rules.Add(new MoneyCreationRule(options));
        if (options.EnableItemCreationRule) _rules.Add(new ItemCreationRule(options));
        if (options.EnableQiGemRule) _rules.Add(new QiGemCreationRule(options));
    }

    public IReadOnlyList<IRule> Rules => _rules;

    /// <summary>Theo dõi Óc chó vàng của đội. Chỉ trả cảnh báo cho host, không cộng điểm cho người chơi nào.</summary>
    public List<WalnutAlert> ObserveWalnuts(WalnutSample sample) =>
        _o.EnableWalnutMonitor ? _walnuts.Observe(sample) : new List<WalnutAlert>();

    /// <summary>Thêm luật tự viết (gói luật của cộng đồng).</summary>
    public void AddRule(IRule rule) => _rules.Add(rule);

    /// <summary>Gọi một lần mỗi vòng chụp, trước khi quan sát từng farmhand.</summary>
    public void BeginRound(WorldSample world, long tick)
    {
        _world.Update(world, tick);
        Safe("máy, vật nuôi, công trình", () =>
        {
            _watchers ??= new WorldWatchers(_o);
            foreach (var hit in _watchers.Update(world, id => _names.ContainsKey(id)))
            {
                if (hit.Owner == 0) { _notices.Add(new TeamAlert("[Thử nghiệm] " + hit.Explanation)); continue; }
                bool counts = !hit.Experimental || _o.ExperimentalCountsScore;
                AddPending(hit.Owner, new Finding { RuleId = hit.Rule, FarmerId = hit.Owner, FarmerName = _names.GetValueOrDefault(hit.Owner) ?? "", Tick = tick, GameDay = world.GameDay, TimeOfDay = world.TimeOfDay, Points = hit.Points, Fineable = counts, Experimental = hit.Experimental, Summary = hit.Summary, Explanation = hit.Explanation });
                QueueWorldFixes(hit, world.GameDay, tick);
            }
        });
        if (_o.EnableCropGrowthRule)
        {
            _crops ??= new CropGrowthMonitor(_o);
            foreach (var hit in _crops.Update(world, world.GameDay, tick))
            {
                if (hit.Blame.Count == 0) { _cropAlerts.Add(new CropAlert(hit.Location, hit.Count)); continue; }
                foreach (var id in hit.Blame)
                {
                    AddPending(id, new Finding
                    {
                        RuleId = "cay-lon-nhanh", FarmerId = id, FarmerName = _names.GetValueOrDefault(id) ?? "", Tick = tick, GameDay = world.GameDay, TimeOfDay = 0,
                        Points = _o.CropGrowthPoints, Fineable = true,
                        Summary = Loc.T($"cây lớn giữa ngày ở {hit.Location}: {hit.Count} cây", $"mid-day crop growth at {hit.Location}: {hit.Count} crops"),
                        Explanation = Loc.T($"{hit.Count} cây ở {hit.Location} lớn thêm giai đoạn giữa ngày (giai đoạn lớn chỉ đổi lúc qua ngày), và người này đứng một mình ở đó. Có thể là menu cheat cho cây lớn ngay.",
                                            $"{hit.Count} crops at {hit.Location} advanced a growth stage mid-day (growth stages only change overnight), and this player was alone there. Possibly a cheat menu that grows crops instantly."),
                    });
                    PlanCropRevert(id, hit, world.GameDay, tick);
                }
            }
        }
        if (_o.EnableAutoWaterRule)
        {
            _water ??= new WaterMonitor(_o);
            foreach (var hit in _water.Update(world, world.GameDay, tick))
            {
                if (hit.Blame.Count == 0) { _cropAlerts.Add(new CropAlert(hit.Location, hit.Tiles, "ô đất được tưới giữa ngày")); continue; }
                foreach (var id in hit.Blame)
                    AddPending(id, new Finding
                    {
                        RuleId = "tuoi-nuoc", FarmerId = id, FarmerName = _names.GetValueOrDefault(id) ?? "", Tick = tick, GameDay = world.GameDay, TimeOfDay = 0,
                        Points = _o.AutoWaterPoints, Fineable = true,
                        Summary = Loc.T($"{hit.Tiles} ô đất được tưới cùng lúc ở {hit.Location}", $"{hit.Tiles} soil tiles watered at once at {hit.Location}"),
                        Explanation = Loc.T($"{hit.Tiles} ô đất ở {hit.Location} đổi sang đã tưới giữa hai lần chụp" + (hit.CanNearby ? " (dù có người cầm bình tưới, bình tưới chỉ tưới vài chục ô một lần)" : " mà không ai cầm bình tưới") +
                                      ". Mưa, vòi phun và tưới giúp chỉ chạy lúc qua ngày. Có thể là menu cheat tự tưới nước.",
                                      $"{hit.Tiles} soil tiles at {hit.Location} became watered between two samples" + (hit.CanNearby ? " (even with someone holding a watering can, a can only waters a few dozen tiles at once)" : " with nobody holding a watering can") +
                                      ". Rain, sprinklers and helpers only act overnight. Possibly an auto-watering cheat menu."),
                    });
            }
        }
    }

    private void AddPending(long id, Finding f)
    {
        if (!_cropFindings.TryGetValue(id, out var list)) _cropFindings[id] = list = new List<Finding>();
        list.Add(f);
    }

    // ---------------- Hủy cây lớn giữa ngày ----------------

    private sealed class PendingCrop
    {
        public CropRevertPlan Plan = null!;
        public bool Approved;
    }

    private readonly List<PendingCrop> _cropReverts = new();
    private readonly Dictionary<long, int> _cropRevertOverwritten = new();
    private readonly List<CropRevertPlan> _cropApproved = new();
    private readonly List<CropOverwriteNote> _cropOverwriteNotes = new();

    /// <summary>Các lần máy người chơi ghi đè cây vừa bị hủy (để ghi nhật ký).</summary>
    public List<CropOverwriteNote> TakeCropOverwrites() { var l = _cropOverwriteNotes.ToList(); _cropOverwriteNotes.Clear(); return l; }

    /// <summary>Các kế hoạch hủy cây vừa được duyệt (để ghi log CROP-REVERT-PLAN).</summary>
    public List<CropRevertPlan> TakeApprovedCropReverts() { var l = _cropApproved.ToList(); _cropApproved.Clear(); return l; }

    /// <summary>Người này bị ghi đè ba lần liên tiếp sau khi hủy cây: máy họ giữ giá trị cheat, nên các lần hủy sau làm héo cây thay vì đặt lại giai đoạn.</summary>
    public bool CropRevertIneffective(long farmerId) => _cropRevertOverwritten.GetValueOrDefault(farmerId) >= 3;

    private int RandomDelayTicks() => _rng.Next(Math.Max(0, _o.RevertDelayMinSeconds), Math.Max(_o.RevertDelayMinSeconds, _o.RevertDelayMaxSeconds) + 1) * 60;

    /// <summary>
    /// Lên kế hoạch hủy cây nhưng chưa duyệt: chỉ duyệt khi người đó tới mức <see cref="GuardOptions.RevertMinLevel"/> (xem <see cref="ApproveCropReverts"/>).
    /// Giữ các kế hoạch chưa duyệt tới hết ngày để khi người đó tới mức thì hủy luôn các lần cheat nhỏ trước đó (cây chỉ hủy được trong ngày).
    /// </summary>
    private void PlanCropRevert(long id, CropGrowthMonitor.Hit hit, int day, long tick)
    {
        // Ghi đè liên tiếp (cây quay lại đúng trạng thái cheat ngay sau khi hủy) mới tính. Cheat lại lần sau thì hủy vẫn có tác dụng nên đếm lại từ đầu.
        _cropRevertOverwritten[id] = hit.OverwrittenAfterRevert > 0 ? _cropRevertOverwritten.GetValueOrDefault(id) + 1 : 0;
        if (hit.OverwrittenAfterRevert > 0) _cropOverwriteNotes.Add(new CropOverwriteNote(id, _names.GetValueOrDefault(id) ?? "", _cropRevertOverwritten[id], CropRevertIneffective(id)));
        if (!_o.EnableStealthRevert || !_o.RevertCropGrowth) return;
        var items = hit.Crops.Select(c => new CropRevertItem(c.X, c.Y, c.Before.SeedId, c.Before.Phase, c.Before.DayOfPhase, c.Before.FullyGrown)).ToList();
        _cropReverts.Add(new PendingCrop { Plan = new CropRevertPlan(id, _names.GetValueOrDefault(id) ?? "", hit.Location, day, long.MaxValue, items, Kill: CropRevertIneffective(id)) });
    }

    /// <summary>
    /// Duyệt các kế hoạch hủy cây của người này nếu họ đang ở mức hủy ngầm: đặt giờ hủy sau khoảng trễ ngẫu nhiên. Đã duyệt thì giữ nguyên dù điểm giảm dần
    /// sau đó (điểm giảm theo thời gian, không nên làm mất việc hủy đã quyết định).
    /// </summary>
    private void ApproveCropReverts(PlayerSample s)
    {
        if (_cropReverts.Count == 0) return;
        if (Scorer.GetLevel(s.FarmerId, s.Tick, s.GameDay) < _o.RevertMinLevel) return;
        foreach (var p in _cropReverts.Where(p => !p.Approved && p.Plan.FarmerId == s.FarmerId))
        {
            p.Approved = true;
            p.Plan = p.Plan with { DueTick = s.Tick + RandomDelayTicks() };
            _cropApproved.Add(p.Plan);
        }
    }

    /// <summary>Các việc đặt lại cây đã duyệt và tới hạn. Bỏ việc đã qua ngày (cây đã lớn hợp lệ).</summary>
    public List<CropRevertPlan> TakeDueCropReverts(long tick, int day)
    {
        var due = new List<CropRevertPlan>();
        foreach (var p in _cropReverts.ToList())
        {
            if (p.Plan.Day != day) { _cropReverts.Remove(p); continue; }
            if (!p.Approved || p.Plan.DueTick > tick) continue;
            _cropReverts.Remove(p);
            // Máy người chơi cứ ghi đè lại việc đặt lại giai đoạn: chuyển sang làm héo đúng những cây bị cheat (không ghi đè lại được một cây đã chết trên bản đồ host).
            due.Add(CropRevertIneffective(p.Plan.FarmerId) ? p.Plan with { Kill = true } : p.Plan);
        }
        return due;
    }

    private readonly HashSet<(string loc, int x, int y, int day)> _lostFined = new();

    /// <summary>
    /// Báo kết quả hủy cây: <paramref name="applied"/> là cây đã đặt lại hay làm héo, <paramref name="lost"/> là cây không hủy được vì đã biến mất hay đổi loại
    /// (bị thu hoạch, nhổ, trồng cây khác trước giờ hủy). Cây đã được hủy từ kế hoạch khác thì không tính là mất. Nếu bật <see cref="GuardOptions.FineLostCrops"/>
    /// thì mỗi cây mất (mỗi cây chỉ phạt một lần trong ngày) bị cộng <see cref="GuardOptions.LostCropFineGold"/> vào nợ.
    /// </summary>
    public void ReportCropReverted(CropRevertPlan plan, IEnumerable<CropRevertItem> applied, IEnumerable<CropRevertItem> lost, long tick)
    {
        foreach (var c in applied) _crops?.NoteReverted(plan.Location, c.X, c.Y, tick, new CropState(c.X, c.Y, c.SeedId, c.Phase, c.DayOfPhase, c.FullyGrown, false));
        if (!_o.FineLostCrops || !_o.EnableRevertDebt || _o.LostCropFineGold <= 0) return;
        if (!_lastMoney.TryGetValue(plan.FarmerId, out var m) || !m.separate) return;   // ví chung: không bao giờ trừ tiền
        int count = 0;
        foreach (var c in lost)
            if (_lostFined.Add((plan.Location, c.X, c.Y, plan.Day))) count++;
        if (count == 0) return;
        int amount = count * _o.LostCropFineGold;
        if (!_debt.TryGetValue(plan.FarmerId, out var st)) _debt[plan.FarmerId] = st = new DebtState { Name = plan.FarmerName };
        st.Amount += amount;
        st.Principal += amount;
        RevertQueueVersion++;
        _fines.Add(new MovementFine(plan.FarmerId, plan.FarmerName, amount, Loc.T($"{count} cây cheat không hủy được ở {plan.Location} ({_o.LostCropFineGold}g mỗi cây)", $"{count} cheated crops that could not be reverted at {plan.Location} ({_o.LostCropFineGold}g each)"), st.Amount));
        CollectFineNow(plan.FarmerId, plan.FarmerName, amount);
    }

    // ---------------- Cô lập lỗi ----------------

    private readonly Dictionary<string, (int count, string last, int reported)> _engineErrors = new();

    private void Safe(string step, Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            var cur = _engineErrors.TryGetValue(step, out var c) ? c : (0, "", 0);
            _engineErrors[step] = (cur.Item1 + 1, ex.GetType().Name + ": " + ex.Message, cur.Item3);
        }
    }

    private T? Safe<T>(string step, Func<T> func) where T : class
    {
        T? result = null;
        Safe(step, (Action)(() => { result = func(); }));
        return result;
    }

    /// <summary>Tổng số lỗi đã bắt được theo từng bước (một bước lỗi không làm dừng các bước và người chơi khác). Dùng cho svguard doctor.</summary>
    public IReadOnlyDictionary<string, (int count, string last)> EngineErrors => _engineErrors.ToDictionary(kv => kv.Key, kv => (kv.Value.count, kv.Value.last));

    /// <summary>Các bước vừa có lỗi mới kể từ lần lấy trước (để lớp mod ghi log, không ghi lặp mỗi tick).</summary>
    public List<(string step, int count, string last)> TakeNewErrors()
    {
        var list = new List<(string, int, string)>();
        foreach (var (step, v) in _engineErrors.ToList())
        {
            if (v.count > v.reported && (v.reported == 0 || v.count / 100 > v.reported / 100)) list.Add((step, v.count, v.last));
            _engineErrors[step] = (v.count, v.last, v.count);
        }
        return list;
    }

    public ObserveResult Observe(PlayerSample sample)
    {
        var res = new ObserveResult();
        _names[sample.FarmerId] = sample.Name;
        _curDay = sample.GameDay;
        Safe("ví chung", () => RecordTeamMoney(sample));
        if (sample.SourceOnly) { Safe("sổ cái (chỉ học nguồn)", () => GetLedger(sample.FarmerId).Observe(sample)); return res; }   // không chấm điểm, không phản ứng
        Safe("trừ nợ", () => PlanDebtPayment(sample));
        var ledger = GetLedger(sample.FarmerId);
        var events = Safe("sổ cái", () => ledger.Observe(sample)) ?? new List<UnmatchedEvent>();
        foreach (var ev in events)
        {
            foreach (var rule in _rules)
            {
                Safe($"luật {rule.Id}", () =>
                {
                    var f = rule.Evaluate(ev);
                    if (f == null || f.Points <= 0 || Exempt(sample.FarmerId, f.RuleId)) return;
                    res.Findings.Add(f);
                    if (ev is UnmatchedItem taintedItem) RegisterTaint(sample.FarmerId, taintedItem.ItemId, taintedItem.Count, sample.Tick);
                    var esc = Scorer.Add(f);
                    if (esc != null && (res.Escalated == null || esc > res.Escalated)) res.Escalated = esc;
                });
            }
        }
        var behavior = new List<Finding>();
        void Run(string step, bool enabled, Func<IEnumerable<Finding>> f)
        {
            if (!enabled) return;
            var found = Safe(step, () => f().ToList());
            if (found != null) behavior.AddRange(found);
        }
        var (skill, move) = GetTrackers(sample.FarmerId);
        var (energy, friend) = GetExtra(sample.FarmerId);
        if (!_extra2.TryGetValue(sample.FarmerId, out var x2)) _extra2[sample.FarmerId] = x2 = (new ToolUpgradeTracker(_o), new ProfessionTracker(_o), new IridiumTracker(_o));
        if (!_extra3.TryGetValue(sample.FarmerId, out var x3)) _extra3[sample.FarmerId] = x3 = (new BackpackTracker(_o), new HouseUpgradeTracker(_o));
        Run("kỹ năng", _o.EnableSkillRule, () => skill.Observe(sample));
        Run("di chuyển", _o.EnableMovementRule, () => move.Observe(sample));
        Run("năng lượng", _o.EnableEnergyRule, () => energy.Observe(sample));
        Run("thân thiết", _o.EnableFriendshipRule, () => friend.Observe(sample));
        Run("cây và nước (quy lỗi)", true, () => _cropFindings.Remove(sample.FarmerId, out var cropFindings) ? cropFindings : new List<Finding>());
        Safe("ghi nhận bình tưới", () => { if (sample.UsingWateringCan) (_water ??= new WaterMonitor(_o)).NoteCanUse(sample.Location, sample.Tick); });
        Run("công cụ", _o.EnableToolUpgradeRule, () => x2.tool.Observe(sample));
        Run("nghề", _o.EnableProfessionRule, () => x2.prof.Observe(sample));
        Run("Iridium", _o.EnableIridiumRule, () => x2.irid.Observe(sample, res.Findings.Any(f => f.RuleId == "tao-do")));
        Run("túi đồ", _o.EnableBackpackRule, () => x3.bag.Observe(sample));
        Run("nâng nhà", _o.EnableHouseUpgradeRule, () => x3.house.Observe(sample));
        foreach (var f in behavior)
        {
            if (f.Points <= 0 || Exempt(sample.FarmerId, f.RuleId)) continue;
            res.Findings.Add(f);
            if (f.Experimental && !_o.ExperimentalCountsScore) continue;   // thử nghiệm: chỉ ghi nhật ký
            Safe("chấm điểm", () =>
            {
                var esc = Scorer.Add(f);
                if (esc != null && (res.Escalated == null || esc > res.Escalated)) res.Escalated = esc;
            });
        }
        Safe("duyệt hủy cây", () => ApproveCropReverts(sample));
        Safe("hạn phạt lên đồ", () => RefreshPenalty(sample, res));
        foreach (var f in res.Findings.ToList()) { Safe("lên kế hoạch hủy", () => PlanRevert(sample, f, res)); Safe("phạt tiền", () => TryFine(sample, f)); }
        Safe("làm mới điểm", () => Scorer.Refresh(sample.Tick, sample.GameDay));
        return res;
    }

    /// <summary>Báo thùng giao hàng của người này có giá trị <paramref name="value"/>, cuối ngày sẽ trả tiền tương ứng.</summary>
    public void NotifyShippingPayout(long farmerId, double value) => GetLedger(farmerId).AddPayout(value);

    /// <summary>
    /// Nguồn hợp lệ: host thấy <paramref name="farmerId"/> vừa nhận phần thưởng <paramref name="amount"/> Đá quý
    /// (mục của người này rời khỏi unclaimedRewards của một đơn Qi đã xong). Dùng cho cả farmhand lẫn host.
    /// </summary>
    public void NotifyQiGemClaim(long farmerId, int amount, long tick, string source) =>
        GetLedger(farmerId).AddQiGemCredit(amount, tick, source);

    /// <summary>
    /// Nguồn hợp lệ: sự kiện team.addQiGemsToTeam. Chưa rõ máy nào nhận nên ghi cho mọi người đang theo dõi;
    /// mỗi người chỉ dùng được một lần, đúng số.
    /// </summary>
    public void NotifyQiGemTeamGrant(IEnumerable<long> farmerIds, int amount, long tick)
    {
        foreach (var id in farmerIds) GetLedger(id).AddQiGemCredit(amount, tick, "sự kiện Đá quý của đội");
    }

    // ---------------- Nợ do hủy không đủ (cho vay có phạt) ----------------
    //
    // Phần tiền gian lận mà người chơi đã tiêu mất trước khi host kịp hủy trở thành nợ. Nợ chạy như một khoản vay có phạt, để người đó vẫn sống được:
    // chỉ trừ một phần mỗi khoản tiền vào, luôn chừa một mức tiền tối thiểu trong ví, phạt một lần khi tạo nợ, và (tùy chọn) lãi mỗi ngày và mức trả tối thiểu cuối ngày.
    // Phí phạt và lãi cộng lại không vượt một tỉ lệ của gốc nên nợ không phình mãi.

    private sealed class DebtState
    {
        public string Name = "";
        public int Amount;      // còn nợ (đã gồm phạt và lãi)
        public int Principal;   // tổng phần gian lận chưa hủy được (gốc)
        public int Extra;       // tổng phạt và lãi đã cộng thêm
    }

    private readonly Dictionary<long, DebtState> _debt = new();
    private readonly List<DebtPayment> _debtPayments = new();
    private readonly Dictionary<long, (int money, bool separate)> _lastMoney = new();
    private readonly Dictionary<long, int> _earnedToday = new();
    private readonly Dictionary<long, int> _paidToday = new();

    public int GetDebt(long farmerId) => _debt.TryGetValue(farmerId, out var d) ? d.Amount : 0;

    /// <summary>Phí phạt đã cộng vào nợ ở lần <see cref="ReportRevertOutcome"/> gần nhất (để ghi log).</summary>
    public int LastDebtPenalty { get; private set; }

    /// <summary>Mọi khoản nợ hiện có (id → số tiền), để hiển thị.</summary>
    public IReadOnlyDictionary<long, int> Debts => _debt.ToDictionary(kv => kv.Key, kv => kv.Value.Amount);

    public List<DebtDto> ExportDebts() => _debt.Select(kv => new DebtDto(kv.Key, kv.Value.Name, kv.Value.Amount, kv.Value.Principal, kv.Value.Extra)).ToList();

    public void ImportDebts(IEnumerable<DebtDto> debts)
    {
        foreach (var d in debts)
        {
            if (d.Amount <= 0) continue;
            var st = _debt.TryGetValue(d.FarmerId, out var cur) ? cur : _debt[d.FarmerId] = new DebtState { Name = d.FarmerName };
            st.Amount += d.Amount;
            st.Principal += d.Principal > 0 ? d.Principal : d.Amount;   // file cũ không có gốc: coi cả khoản là gốc
            st.Extra += Math.Max(0, d.Extra);
        }
        RevertQueueVersion++;
    }

    /// <summary>Xóa nợ của một người (host tha, ví dụ khi hóa ra bắt nhầm).</summary>
    public int ForgiveDebt(long farmerId)
    {
        int had = GetDebt(farmerId);
        if (_debt.Remove(farmerId)) RevertQueueVersion++;
        return had;
    }

    /// <summary>Số tiền tối đa cộng thêm (phạt và lãi) còn được phép với khoản nợ này.</summary>
    private int ExtraRoom(DebtState st) =>
        Math.Max(0, (int)(st.Principal * (double)Math.Max(0, _o.RevertDebtMaxExtraPercent) / 100.0) - st.Extra);

    /// <summary>
    /// Báo kết quả một việc hủy tiền đã được phép thực hiện: <paramref name="appliedAmount"/> là số thật sự lấy lại được (0 nếu ví đã cạn).
    /// Phần chưa lấy lại được thành nợ (nếu bật), cộng thêm phí phạt một lần. Trả về phần gian lận chưa hủy được (không tính phí phạt);
    /// phí phạt xem ở <see cref="LastDebtPenalty"/>.
    /// </summary>
    public int ReportRevertOutcome(PlannedRevert plan, int appliedAmount, long tick)
    {
        LastDebtPenalty = 0;
        if (plan.Action.Kind == RevertKind.Money && _earnedToday.TryGetValue(plan.FarmerId, out var earned))
            _earnedToday[plan.FarmerId] = Math.Max(0, earned - plan.Action.Amount);   // tiền gian lận không phải thu nhập cho khoản trả tối thiểu
        if (appliedAmount > 0) ReportReverted(plan.FarmerId, plan.Action with { Amount = appliedAmount }, tick);
        if (plan.Action.Kind != RevertKind.Money || !_o.EnableRevertDebt) return 0;
        int remainder = plan.Action.Amount - Math.Max(0, appliedAmount);
        if (remainder <= 0) return 0;
        if (!_debt.TryGetValue(plan.FarmerId, out var st)) _debt[plan.FarmerId] = st = new DebtState { Name = plan.FarmerName };
        st.Principal += remainder;
        int penalty = (int)Math.Ceiling(remainder * (double)Math.Max(0, _o.RevertDebtPenaltyPercent) / 100.0);
        penalty = Math.Min(penalty, ExtraRoom(st));
        st.Amount += remainder + penalty;
        st.Extra += penalty;
        LastDebtPenalty = penalty;
        RevertQueueVersion++;
        return remainder;
    }

    /// <summary>Lấy các khoản trừ nợ vừa được lên cho vòng quan sát này (lớp mod thực hiện rồi gọi <see cref="ReportDebtPaid"/>).</summary>
    public List<DebtPayment> TakeDebtPayments()
    {
        var list = _debtPayments.ToList();
        _debtPayments.Clear();
        return list;
    }

    /// <summary>Báo số nợ đã trừ thật. Tiền giảm do trừ nợ không được coi là tiền tiêu. Trả về nợ còn lại.</summary>
    public int ReportDebtPaid(long farmerId, int paid, long tick)
    {
        if (paid <= 0) return GetDebt(farmerId);
        var st = _debt.TryGetValue(farmerId, out var cur) ? cur : null;
        int left = Math.Max(0, (st?.Amount ?? 0) - paid);
        if (st == null || left == 0) _debt.Remove(farmerId);
        else st.Amount = left;
        _paidToday[farmerId] = _paidToday.GetValueOrDefault(farmerId) + paid;
        GetLedger(farmerId).ExpectLoss(RevertAction.Money(paid), tick);
        RevertQueueVersion++;
        return left;
    }

    // ---------------- Phạt tiền cho cheat di chuyển ----------------

    private readonly List<MovementFine> _fines = new();
    private readonly Dictionary<long, (int day, int count)> _fineCount = new();
    private readonly Dictionary<long, long> _fineLastTick = new();

    /// <summary>Lấy các khoản phạt vừa cộng (lớp mod ghi log DEBT-FINE).</summary>
    public List<MovementFine> TakeFines()
    {
        var list = _fines.ToList();
        _fines.Clear();
        return list;
    }

    /// <summary>
    /// Phạt một lần cheat di chuyển bằng cách cộng vào nợ (không trừ ngay: trừ dần theo luật khoản vay). Điều kiện: bật phạt và nợ,
    /// ví riêng, người đó đã tới mức tối thiểu, chưa quá số lần mỗi ngày, cách lần phạt trước đủ lâu.
    /// </summary>
    /// <summary>
    /// Vừa cộng một khoản phạt vào nợ: nếu bật <see cref="GuardOptions.FineTakeFromWallet"/>, lên ngay việc trừ phần có sẵn trong ví (vượt mức chừa lại
    /// <see cref="GuardOptions.RevertDebtKeepMoney"/>) tới hết khoản phạt vừa thêm. Phần còn lại vẫn là nợ, trừ dần theo các khoản tiền vào. Chỉ ví riêng.
    /// </summary>
    private void CollectFineNow(long id, string name, int fineAmount)
    {
        if (!_o.FineTakeFromWallet || fineAmount <= 0 || !_debt.TryGetValue(id, out var st)) return;
        if (IsRevertBlocked(id, RevertKind.Money)) return;   // máy họ ghi đè tiền host trừ: không thu từ ví nữa (nợ vẫn ghi)
        if (!_lastMoney.TryGetValue(id, out var m) || !m.separate) return;
        int keep = Math.Max(0, _o.RevertDebtKeepMoney);
        int amount = Math.Min(Math.Min(fineAmount, st.Amount), Math.Max(0, m.money - keep));
        if (amount > 0) _debtPayments.Add(new DebtPayment(id, name, amount, keep));
    }

    /// <summary>Tiền phạt cho một loại vi phạm theo mã luật (0 là không phạt).</summary>
    public int FineGoldFor(string ruleId)
    {
        int own = OwnFineGold(ruleId);
        return own > 0 ? own : Math.Max(0, _o.FineGoldAll);   // luật chưa có mức riêng dùng mức chung
    }

    private int OwnFineGold(string ruleId) => ruleId switch
    {
        "di-chuyen" => _o.FineGoldMovement,
        "cay-lon-nhanh" => _o.FineGoldCrop,
        "nang-luong" => _o.FineGoldEnergy,
        "than-thiet" => _o.FineGoldFriendship,
        "tuoi-nuoc" => _o.FineGoldWater,
        "nang-cap-cong-cu" => _o.FineGoldTool,
        "nghe-sai" => _o.FineGoldProfession,
        "iridium" => _o.FineGoldIridium,
        "may-nhanh" => _o.FineGoldMachine,
        "tui-do" => _o.FineGoldBackpack,
        "vat-nuoi" => _o.FineGoldAnimal,
        "xay-nhanh" => _o.FineGoldBuild,
        "nang-nha" => _o.FineGoldHouse,
        _ => 0,
    };

    private readonly Dictionary<(long, string), (int day, int count)> _fineCountByRule = new();
    private readonly Dictionary<(long, string), long> _fineLastByRule = new();

    private void TryFine(PlayerSample s, Finding f)
    {
        if (!f.Fineable || !_o.EnableMovementFine || !_o.EnableRevertDebt || !s.SeparateWallet) return;
        int gold = FineGoldFor(f.RuleId);
        if (gold <= 0) return;
        if (Scorer.GetLevel(s.FarmerId, s.Tick, s.GameDay) < _o.MovementFineMinLevel) return;
        var key = (s.FarmerId, f.RuleId);                                   // giới hạn và thời gian chờ tính riêng từng loại vi phạm
        if (_fineLastByRule.TryGetValue(key, out var last) && s.Tick - last < _o.MovementFineCooldownSeconds * 60L) return;
        var (day, count) = _fineCountByRule.TryGetValue(key, out var c) ? c : (s.GameDay, 0);
        if (day != s.GameDay) count = 0;
        if (count >= Math.Max(0, _o.MovementFineMaxPerDay)) return;
        _fineCountByRule[key] = (s.GameDay, count + 1);
        _fineLastByRule[key] = s.Tick;
        if (!_debt.TryGetValue(s.FarmerId, out var st)) _debt[s.FarmerId] = st = new DebtState { Name = s.Name };
        st.Amount += gold;
        st.Principal += gold;          // tiền phạt là gốc, không cộng thêm phí phạt nợ
        RevertQueueVersion++;
        _fines.Add(new MovementFine(s.FarmerId, s.Name, gold, f.Summary, st.Amount));
        CollectFineNow(s.FarmerId, s.Name, gold);
    }

    // ---------------- Hình phạt tự nhiên lên đồ của người cheat ----------------

    private readonly Dictionary<long, int> _penaltyUntilDay = new();

    /// <summary>Người này đang bị phạt lên đồ (máy, cây, vật nuôi của họ) ở ngày game <paramref name="day"/> không.</summary>
    public bool IsPenalized(long farmerId, int day) => _penaltyUntilDay.TryGetValue(farmerId, out var until) && day <= until;

    /// <summary>Những người đang bị phạt lên đồ ở ngày <paramref name="day"/>.</summary>
    public List<long> PenalizedFarmers(int day) => _penaltyUntilDay.Where(kv => day <= kv.Value).Select(kv => kv.Key).ToList();

    // ---------------- Mod được phép: bỏ qua luật cho người cài mod hợp lệ ----------------

    private readonly Dictionary<long, HashSet<string>> _exempt = new();

    /// <summary>Đặt các mã luật bỏ qua cho một người (từ danh sách mod được phép). Rỗng là xóa.</summary>
    public void SetExemptRules(long farmerId, IEnumerable<string> ruleIds)
    {
        var set = new HashSet<string>(ruleIds, StringComparer.OrdinalIgnoreCase);
        if (set.Count == 0) _exempt.Remove(farmerId); else _exempt[farmerId] = set;
    }

    public IReadOnlyCollection<string> ExemptRules(long farmerId) => _exempt.TryGetValue(farmerId, out var s) ? s : Array.Empty<string>();

    private bool Exempt(long farmerId, string ruleId) => _exempt.TryGetValue(farmerId, out var s) && s.Contains(ruleId);

    /// <summary>Hạn phạt còn hiệu lực (từ ngày <paramref name="today"/> trở đi), để ghi ra file.</summary>
    public List<PenaltyDto> ExportPenalties(int today) => _penaltyUntilDay.Where(kv => kv.Value >= today).Select(kv => new PenaltyDto(kv.Key, kv.Value)).ToList();

    /// <summary>Nhập hạn phạt đã ghi: giữ hạn xa hơn nếu đã có.</summary>
    public void ImportPenalties(IEnumerable<PenaltyDto> penalties)
    {
        foreach (var p in penalties)
            if (!_penaltyUntilDay.TryGetValue(p.FarmerId, out var cur) || p.UntilDay > cur) _penaltyUntilDay[p.FarmerId] = p.UntilDay;
    }

    // ---------------- Hoàn tác khi phạt nhầm ----------------

    /// <summary>Trừ lại điểm nghi ngờ của một người (hoàn tác).</summary>
    public void AdjustScore(long farmerId, double delta, long tick, int day) => Scorer.Adjust(farmerId, delta, tick, day);

    /// <summary>Xóa tối đa <paramref name="amount"/> nợ của một người (hoàn tác). Trả về số đã xóa; phần chưa xóa được là phần người đó đã bị trừ rồi.</summary>
    public int ForgiveDebtAmount(long farmerId, int amount)
    {
        if (amount <= 0 || !_debt.TryGetValue(farmerId, out var st)) return 0;
        int take = Math.Min(amount, st.Amount);
        st.Amount -= take;
        st.Principal = Math.Max(0, st.Principal - take);
        if (st.Amount <= 0) _debt.Remove(farmerId);
        RevertQueueVersion++;
        return take;
    }

    /// <summary>Host vừa trả lại tiền cho một người (hoàn tác): khoản tiền vào này là nguồn hợp lệ, không bị tính là tiền gian lận.</summary>
    public void NotifyRefund(long farmerId, int amount, long tick) => GetLedger(farmerId).AddOrderMoney(amount, tick);

    /// <summary>Host vừa tự đổi trạng thái một cây (hoàn tác): đặt mốc so sánh để không bị tính là cây lớn bất thường.</summary>
    public void RebaseCrop(string location, int x, int y, string seedId, int phase, int dayOfPhase, bool fullyGrown) =>
        _crops?.Rebase(location, x, y, new CropState(x, y, seedId, phase, dayOfPhase, fullyGrown, false));

    /// <summary>Gỡ hình phạt lên đồ của một người (hoàn tác).</summary>
    public void ClearPenalty(long farmerId)
    {
        if (_penaltyUntilDay.Remove(farmerId)) RevertQueueVersion++;
    }

    // ---------------- Đồ dính cheat chuyển qua rương ----------------

    private sealed class Taint { public int Count; public long Expire; }
    private readonly Dictionary<(long farmer, string item), List<Taint>> _taint = new();

    private void RegisterTaint(long farmerId, string itemId, int count, long tick)
    {
        if (!_o.EnableChestWatch || count <= 0) return;
        var key = (farmerId, itemId);
        if (!_taint.TryGetValue(key, out var list)) _taint[key] = list = new List<Taint>();
        list.Add(new Taint { Count = count, Expire = tick + Math.Max(1, _o.TaintTtlSeconds) * 60L });
    }

    /// <summary>Số món "dính cheat" (vừa bị báo không rõ nguồn, còn hạn) của một người với một loại đồ.</summary>
    public int TaintedCount(long farmerId, string itemId, long tick) =>
        _taint.TryGetValue((farmerId, itemId), out var list) ? list.Where(t => t.Expire >= tick).Sum(t => t.Count) : 0;

    /// <summary>
    /// Lớp mod thấy <paramref name="farmerId"/> cất <paramref name="count"/> món <paramref name="itemId"/> vào một rương trên bản đồ host. Việc cất không phải bán hay đổi
    /// nên không thành nguồn hợp lệ cho sổ cái. Trả về số món trong đó là đồ dính cheat (và trừ khỏi danh sách theo dõi).
    /// </summary>
    public int NotifyChestDeposit(long farmerId, string itemId, int count, long tick)
    {
        if (count <= 0) return 0;
        GetLedger(farmerId).ExpectLoss(RevertAction.Item(itemId, count), tick);   // lần giảm này là cất rương, không phải bán, nên không thành tín dụng
        if (!_taint.TryGetValue((farmerId, itemId), out var list)) return 0;
        int need = count, taken = 0;
        foreach (var t in list.Where(t => t.Expire >= tick))
        {
            if (need <= 0) break;
            int x = Math.Min(t.Count, need);
            t.Count -= x; need -= x; taken += x;
        }
        list.RemoveAll(t => t.Count <= 0 || t.Expire < tick);
        if (list.Count == 0) _taint.Remove((farmerId, itemId));
        return taken;
    }

    private bool AnyWorldPenalty => _o.PenaltySlowMachines || _o.PenaltySlowCrops || _o.PenaltyHurtAnimals;

    /// <summary>Làm mới thời hạn phạt khi người đó còn bị bắt ở mức đủ cao (tính cả khi lần bắt này là lần đưa họ tới mức đó).</summary>
    private void RefreshPenalty(PlayerSample s, ObserveResult res)
    {
        if (!AnyWorldPenalty || res.Findings.Count == 0) return;
        if (Scorer.GetLevel(s.FarmerId, s.Tick, s.GameDay) < _o.PenaltyMinLevel) return;
        int until = s.GameDay + Math.Max(0, _o.PenaltyDays);
        if (!_penaltyUntilDay.TryGetValue(s.FarmerId, out var oldUntil) || until > oldUntil) { _penaltyUntilDay[s.FarmerId] = until; RevertQueueVersion++; }   // đổi hạn thì ghi lại file
    }

    private bool DebtActive => _o.EnableRevertDebt && (_o.EnableStealthRevert || _o.EnableMovementFine);

    private void PlanDebtPayment(PlayerSample s)
    {
        bool earnedNow = false;
        if (_lastMoney.TryGetValue(s.FarmerId, out var last) && last.separate && s.SeparateWallet && DebtActive && s.Money > last.money)
        {
            int gain = s.Money - last.money;
            _earnedToday[s.FarmerId] = _earnedToday.GetValueOrDefault(s.FarmerId) + gain;
            earnedNow = true;
        }
        if (s.SeparateWallet && DebtActive && !IsRevertBlocked(s.FarmerId, RevertKind.Money) && _debt.TryGetValue(s.FarmerId, out var d) && d.Amount > 0)
        {
            int keep = Math.Max(0, _o.RevertDebtKeepMoney);
            int room = Math.Max(0, s.Money - keep);                          // luôn chừa mức tiền tối thiểu trong ví
            int amount = 0;
            if (_o.FineTakeFromWallet)
            {
                // Thu nợ thẳng từ ví: phần tiền vượt mức chừa lại bị trừ, mỗi lần chụp (tiền có sẵn lúc vào ván, tiền mới vào, nợ mới).
                amount = Math.Min(d.Amount, room);
            }
            else if (earnedNow)
            {
                // Khoản vay: chỉ trừ một phần của mỗi khoản tiền vào.
                int gain = s.Money - last.money;
                double usable = gain * Math.Clamp(_o.RevertDebtPercentOfGain, 0, 100) / 100.0;
                amount = (int)Math.Min(d.Amount, Math.Min(usable, room));
            }
            if (amount > 0) _debtPayments.Add(new DebtPayment(s.FarmerId, s.Name, amount, keep));
        }
        _lastMoney[s.FarmerId] = (s.Money, s.SeparateWallet);
    }

    /// <summary>
    /// Cuối ngày game: cộng lãi (nếu bật, có giới hạn), và nếu người đó có kiếm tiền trong ngày thì lên khoản trả tối thiểu cuối ngày (nếu bật).
    /// Khoản trả lấy qua <see cref="TakeDebtPayments"/> như các khoản trả khác. Trả về các khoản lãi vừa cộng để ghi log.
    /// </summary>
    public List<DebtInterest> EndOfDay(long tick)
    {
        var interest = new List<DebtInterest>();
        if (DebtActive)
        {
            foreach (var (id, st) in _debt.ToList())
            {
                if (st.Amount <= 0) continue;
                if (_o.RevertDebtDailyInterestPercent > 0)
                {
                    int add = (int)Math.Ceiling(st.Amount * (double)_o.RevertDebtDailyInterestPercent / 100.0);
                    add = Math.Min(add, ExtraRoom(st));
                    if (add > 0)
                    {
                        st.Amount += add; st.Extra += add;
                        interest.Add(new DebtInterest(id, st.Name, add, st.Amount));
                        RevertQueueVersion++;
                    }
                }
                int earned = _earnedToday.GetValueOrDefault(id);
                if (_o.RevertDebtDayEndMinPercent > 0 && earned > 0 && _lastMoney.TryGetValue(id, out var m) && m.separate)
                {
                    int keep = Math.Max(0, _o.RevertDebtKeepMoney);
                    int target = (int)Math.Ceiling(earned * (double)Math.Clamp(_o.RevertDebtDayEndMinPercent, 0, 100) / 100.0) - _paidToday.GetValueOrDefault(id);
                    int amount = Math.Min(st.Amount, Math.Min(target, Math.Max(0, m.money - keep)));
                    if (amount > 0) _debtPayments.Add(new DebtPayment(id, st.Name, amount, keep));
                }
            }
        }
        _earnedToday.Clear();
        _paidToday.Clear();
        return interest;
    }

    // ---------------- Ví chung: cảnh báo tiền chung tăng không rõ nguồn ----------------

    private sealed class TeamDebt { public long Tick; public double Gold; public int Day, Time; }
    private readonly List<TeamDebt> _teamDebts = new();
    private readonly List<TeamMoneyAlert> _teamAlerts = new();
    private int? _teamPrev, _teamCur;
    private int _teamDay, _teamTime;

    private void RecordTeamMoney(PlayerSample s)
    {
        if (s.SeparateWallet) { _teamCur = null; return; }
        _teamCur = s.Money; _teamDay = s.GameDay; _teamTime = s.TimeOfDay;
    }

    /// <summary>Các lần tiền chung tăng không ghép được nguồn của ai (ví chung nên không biết ai làm). Lớp mod báo host, không cộng điểm ai.</summary>
    public List<TeamMoneyAlert> TakeTeamMoneyAlerts() { var l = _teamAlerts.ToList(); _teamAlerts.Clear(); return l; }

    /// <summary>Gọi một lần sau khi mọi người trong vòng chụp đã được quan sát: so tiền chung với nguồn hợp lệ của tất cả mọi người (đã quan sát, kể cả host nếu được nạp để học nguồn).</summary>
    public void EndRound(long tick)
    {
        if (_teamCur is int cur)
        {
            if (_teamPrev is int p && cur > p) _teamDebts.Add(new TeamDebt { Tick = tick, Gold = cur - p, Day = _teamDay, Time = _teamTime });
            _teamPrev = cur;
            _teamCur = null;
        }
        else _teamPrev = null;       // ví riêng hay không có ai trong vòng này: bỏ mốc
        foreach (var d in _teamDebts.ToList())
        {
            double rest = d.Gold;
            foreach (var ledger in _ledgers.Values) { rest = ledger.ExplainMoney(rest, tick); if (rest <= 0) break; }
            d.Gold = rest;
            if (d.Gold <= 0.5) { _teamDebts.Remove(d); continue; }
            if (tick - d.Tick < _o.GraceTicks) continue;
            if (_o.TeamMoneyAlertMinGold > 0 && d.Gold >= _o.TeamMoneyAlertMinGold) _teamAlerts.Add(new TeamMoneyAlert((int)d.Gold, d.Day, d.Time));
            _teamDebts.Remove(d);
        }
    }

    // ---------------- Hủy ngầm (tùy chọn) ----------------

    /// <summary>Số việc hủy đang chờ tới hạn (để test và để hiển thị).</summary>
    public int PendingReverts => _revertQueue.Count;

    /// <summary>Tăng mỗi khi hàng chờ hủy đổi (thêm, gộp, lấy, hoãn, nhập): lớp mod dùng để biết khi nào cần ghi lại file.</summary>
    public int RevertQueueVersion { get; private set; }

    /// <summary>Xuất hàng chờ để ghi ra file. <paramref name="nowTick"/> là tick hiện tại; thời gian còn lại tính từ đó.</summary>
    public List<PendingRevertDto> ExportPending(long nowTick) => _revertQueue.Select(q => new PendingRevertDto(
        q.FarmerId, q.FarmerName, q.RuleId, q.Action.Kind, q.Action.ItemId, q.Action.Amount, q.Action.Skill, q.Action.ToLevel,
        Math.Max(0, q.DueTick - nowTick))).ToList();

    /// <summary>Nhập hàng chờ đã ghi (sau khi mở lại game). Mỗi việc tới hạn sau đúng thời gian còn lại, tính từ <paramref name="nowTick"/>.</summary>
    public void ImportPending(IEnumerable<PendingRevertDto> items, long nowTick)
    {
        foreach (var d in items)
        {
            if (d.Amount <= 0) continue;
            _revertQueue.Add(new PlannedRevert
            {
                FarmerId = d.FarmerId, FarmerName = d.FarmerName, RuleId = d.RuleId, DueTick = nowTick + Math.Max(0, d.RemainingTicks),
                Action = new RevertAction(d.Kind, d.ItemId, d.Amount, d.Skill, d.ToLevel),
            });
        }
        RevertQueueVersion++;
    }

    /// <summary>Xuất ví gom (các khoản nhỏ chưa đủ để hủy) để ghi ra file. Tuổi tính từ <paramref name="nowTick"/>.</summary>
    public List<PoolEntryDto> ExportPool(long nowTick)
    {
        long window = _o.RevertPoolWindowSeconds * 60L;
        var list = new List<PoolEntryDto>();
        foreach (var (key, entries) in _pool)
            foreach (var e in entries)
                if (nowTick - e.tick <= window)
                    list.Add(new PoolEntryDto(key.Item1, key.Item2, key.Item3, key.Item4, e.amount, e.points, Math.Max(0, nowTick - e.tick)));
        return list;
    }

    /// <summary>Nhập ví gom đã ghi (sau khi mở lại game). Khoản đã quá cửa sổ gom thì bỏ.</summary>
    public void ImportPool(IEnumerable<PoolEntryDto> items, long nowTick)
    {
        long window = _o.RevertPoolWindowSeconds * 60L;
        foreach (var d in items)
        {
            if (d.Amount <= 0 || d.AgeTicks > window) continue;
            var key = (d.FarmerId, d.Kind, d.ItemId, d.Skill);
            if (!_pool.TryGetValue(key, out var list)) _pool[key] = list = new List<(long, int, double)>();
            list.Add((nowTick - d.AgeTicks, d.Amount, d.Points));
        }
        RevertQueueVersion++;
    }

    /// <summary>Hoãn một việc chưa thực hiện được (người đó đang offline): thử lại sau <paramref name="seconds"/> giây, không mất.</summary>
    public void DeferRevert(PlannedRevert plan, long tick, int seconds = 10)
    {
        _revertQueue.Add(new PlannedRevert { FarmerId = plan.FarmerId, FarmerName = plan.FarmerName, RuleId = plan.RuleId, Action = plan.Action, DueTick = tick + seconds * 60L });
        RevertQueueVersion++;
    }

    /// <summary>Các việc hủy đang chờ (bản sao), để hiển thị trạng thái.</summary>
    public List<PlannedRevert> PendingRevertList => _revertQueue.ToList();

    /// <summary>Lấy mọi việc hủy đang chờ ngay lập tức, bất kể giờ (lệnh svguard revert now, dùng khi thử).</summary>
    public List<PlannedRevert> TakeAllReverts()
    {
        var all = _revertQueue.ToList();
        _revertQueue.Clear();
        if (all.Count > 0) RevertQueueVersion++;
        return all;
    }

    private void PlanRevert(PlayerSample s, Finding f, ObserveResult res)
    {
        if (!_o.EnableStealthRevert || f.Revert == null) return;
        long id = f.FarmerId;
        if (IsRevertBlocked(id, f.Revert.Kind)) return;   // máy họ đã ghi đè lần hủy trước: ngừng hủy loại này tới hết ngày game
        if (f.Revert.Kind == RevertKind.Money && !s.SeparateWallet) return;   // ví chung: trừ tiền là cả đội mất
        if (!_o.RevertKinds.Contains(f.Revert.Kind.ToString())) return; // loại này host không hủy được nếu thiếu mod đồng hành

        // Gom khoản nhỏ: cheat chia nhỏ (ví dụ +100g liên tục) mỗi khoản chỉ vài phần trăm điểm. Mỗi khoản chưa đủ thì xếp vào "ví chờ hủy"
        // của người đó (trong cửa sổ RevertPoolWindowSeconds); khi người đó tới mức RevertMinLevel (rào chắn thật sự, cần cộng dồn nhiều điểm)
        // thì toàn bộ khoản đã gom cùng khoản mới được hủy gộp thành một việc.
        var poolKey = (id, f.Revert.Kind, f.Revert.ItemId, f.Revert.Skill);
        if (!_pool.TryGetValue(poolKey, out var pool)) _pool[poolKey] = pool = new List<(long, int, double)>();
        long windowTicks = _o.RevertPoolWindowSeconds * 60L;
        pool.RemoveAll(e => s.Tick - e.tick > windowTicks);
        if (Scorer.GetLevel(id, s.Tick, s.GameDay) < _o.RevertMinLevel)
        {
            pool.Add((s.Tick, f.Revert.Amount, f.Points));
            RevertQueueVersion++;   // ví gom đổi: lớp mod ghi lại file
            return;
        }
        int pooledAmount = pool.Sum(e => e.amount);
        double pooledPoints = pool.Sum(e => e.points) + f.Points;
        if (pool.Count > 0) RevertQueueVersion++;
        pool.Clear();
        var action = f.Revert with { Amount = f.Revert.Amount + pooledAmount };
        bool big = pooledPoints >= _o.RevertMinPoints; // việc hủy đáng kể; việc hủy toàn khoản nhỏ không tốn hạn mức và không dùng để nhận ra "bị ghi đè"

        // Phần gian lận hiện lại ngay sau khi vừa hủy: máy người chơi ghi đè. Ngừng hủy để không lặp vô ích.
        var ovKey = (id, f.Revert.Kind);
        if (_lastRevert.TryGetValue(ovKey, out var last)
            && s.Tick - last.tick <= _o.RevertIneffectiveWindowSeconds * 60L
            && action.Amount >= last.amount * 0.8)
        {
            _lastRevert[ovKey] = (long.MinValue / 2, last.amount, last.big);   // mỗi lần hủy chỉ tính một lần "hiện lại"
            int streak = _overwriteStreak.GetValueOrDefault(ovKey) + 1;
            _overwriteStreak[ovKey] = streak;
            if (streak >= Math.Max(1, _o.RevertOverwriteLimit))
            {
                _overwritten[ovKey] = s.GameDay;   // bị ghi đè liên tiếp: ngừng loại này tới hết ngày game, chuyển sang phản ứng khác (cảnh báo, nợ, phạt)
                _overwriteStreak.Remove(ovKey);
                _pool.Remove(poolKey);
                _revertQueue.RemoveAll(q => q.FarmerId == id && q.Action.Kind == f.Revert.Kind);
                RevertQueueVersion++;
                res.RevertIneffective = true;
                return;
            }
        }

        // Đã có việc hủy cùng loại đang chờ: gộp (cộng số lượng, giữ giờ sớm nhất) thay vì xếp thêm một việc có giờ ngẫu nhiên khác.
        // Nhờ vậy cheat liên tiếp được hủy cùng một lúc, không bị rải rác tới 90 giây mỗi lần, và không tốn thêm hạn mức mỗi ngày.
        long gap = _rng.Next(Math.Max(0, _o.RevertDelayMinSeconds) * 60, Math.Max(Math.Max(0, _o.RevertDelayMinSeconds), _o.RevertDelayMaxSeconds) * 60 + 1);
        int at = _revertQueue.FindIndex(q => q.FarmerId == id && q.Action.Kind == action.Kind && q.Action.ItemId == action.ItemId && q.Action.Skill == action.Skill);
        if (at >= 0)
        {
            var old = _revertQueue[at];
            var merged = new PlannedRevert
            {
                FarmerId = id, FarmerName = old.FarmerName, RuleId = old.RuleId,
                Action = old.Action with { Amount = old.Action.Amount + action.Amount, ToLevel = Math.Min(old.Action.ToLevel, action.ToLevel) },
                DueTick = Math.Min(old.DueTick, s.Tick + gap),
            };
            _revertQueue[at] = merged;
            RevertQueueVersion++;
            res.PlannedReverts.Add(merged);
            return;
        }

        if (true)   // hạn mức mỗi ngày áp cho mọi lần hủy, kể cả khoản nhỏ (trước đây khoản nhỏ lọt qua và lặp vô hạn khi máy người chơi ghi đè tiền)
        {
            _revertCounts.TryGetValue(id, out var c);
            if (c.day != s.GameDay) c = (s.GameDay, 0);
            if (c.count >= (big ? _o.RevertMaxPerFarmerPerDay : _o.RevertMaxPerFarmerPerDay * 10)) return;   // khoản nhỏ có hạn mức riêng gấp 10 lần
            _revertCounts[id] = (c.day, c.count + 1);
        }

        var planned = new PlannedRevert
        {
            FarmerId = id, FarmerName = f.FarmerName, Action = action, DueTick = s.Tick + gap, RuleId = f.RuleId,
        };
        _revertQueue.Add(planned);
        RevertQueueVersion++;
        res.PlannedReverts.Add(planned);
    }

    /// <summary>Lấy các việc hủy đã tới hạn. Lớp mod thực hiện rồi gọi <see cref="ReportReverted"/> với phần đã hủy thật.</summary>
    public List<PlannedRevert> TakeDueReverts(long tick)
    {
        var due = _revertQueue.Where(q => q.DueTick <= tick).ToList();
        _revertQueue.RemoveAll(q => q.DueTick <= tick);
        if (due.Count > 0) RevertQueueVersion++;
        return due;
    }

    /// <summary>
    /// Báo phần đã hủy thật. Engine ghi lại để (1) không coi việc tiền hay đồ giảm đi vì hủy là "tiêu" hay "đổi" làm nguồn hợp lệ cho
    /// lần gian lận sau, (2) nhận ra khi máy người chơi ghi đè.
    /// </summary>
    public void ReportReverted(long farmerId, RevertAction applied, long tick)
    {
        if (applied.Amount <= 0) return;
        if (_lastRevert.TryGetValue((farmerId, applied.Kind), out var prevRev) && prevRev.tick != long.MinValue / 2) _overwriteStreak.Remove((farmerId, applied.Kind));   // lần hủy trước không bị ghi đè: chuỗi liên tiếp đứt
        _lastRevert[(farmerId, applied.Kind)] = (tick, applied.Amount, applied.Kind != RevertKind.Money || applied.Amount / Math.Max(1.0, _o.MoneyGoldPerPoint) >= _o.RevertMinPoints);
        GetLedger(farmerId).ExpectLoss(applied, tick);
    }

    /// <summary>Nguồn hợp lệ: người này vừa nhận tiền thưởng của một đơn đặt hàng đặc biệt đã xong (bảng đơn ở thị trấn, bảng Qi...).</summary>
    public void NotifyOrderMoney(long farmerId, int gold, long tick) => GetLedger(farmerId).AddOrderMoney(gold, tick);

    /// <summary>Nguồn hợp lệ: người này vừa nhận tiền thưởng nhiệm vụ thường (QuestLog: moneyReward về 0 khi nhận). Cùng cách ghép với tiền thưởng đơn đặc biệt.</summary>
    public void NotifyQuestMoney(long farmerId, int gold, long tick) => GetLedger(farmerId).AddOrderMoney(gold, tick);

    /// <summary>Nguồn hợp lệ: người này vừa mở một lá thư có tiền hoặc đồ đính kèm.</summary>
    public void NotifyMailReward(long farmerId, MailReward reward, long tick) => GetLedger(farmerId).AddMailReward(reward, tick);

    /// <summary>Nguồn hợp lệ: cá kéo lên có rương kho báu (FishingRod.treasureCaught trên cần câu của người này).</summary>
    public void NotifyFishingTreasure(long farmerId, long tick) => GetLedger(farmerId).AddFishingTreasure(tick);

    public void NotifyDayStarted(long tick)
    {
        foreach (var l in _ledgers.Values) l.OnDayStarted(tick);
    }

    public bool IsMoneyRuleSkipped(long farmerId) =>
        _ledgers.TryGetValue(farmerId, out var l) && l.MoneyRuleSkippedForSharedWallet;

    public void Forget(long farmerId)
    {
        _ledgers.Remove(farmerId);
        _trackers.Remove(farmerId);
        _extra.Remove(farmerId);
        _extra2.Remove(farmerId);
        _extra3.Remove(farmerId);
        _exempt.Remove(farmerId);
        _cropFindings.Remove(farmerId);
        _lastMoney.Remove(farmerId);
    }

    private readonly Dictionary<long, (EnergyTracker energy, FriendshipTracker friend)> _extra = new();
    private CropGrowthMonitor? _crops;
    private WaterMonitor? _water;
    private readonly Dictionary<long, (ToolUpgradeTracker tool, ProfessionTracker prof, IridiumTracker irid)> _extra2 = new();
    private readonly Dictionary<long, (BackpackTracker bag, HouseUpgradeTracker house)> _extra3 = new();
    private WorldWatchers? _watchers;
    private readonly List<TeamAlert> _notices = new();
    public List<TeamAlert> TakeNotices() { var l = _notices.ToList(); _notices.Clear(); return l; }

    // ---------------- Sửa thế giới (máy, vật nuôi), chỉ khi host tự bật ----------------

    public sealed record PlannedFix(long Owner, string OwnerName, WorldFix Fix);
    private readonly List<PlannedFix> _worldFixes = new();
    private readonly Dictionary<(long, string), long> _lastWorldFix = new();
    private readonly Dictionary<(long, string), int> _fixStreak = new();
    private readonly Dictionary<(long, string), int> _fixBlocked = new();
    private readonly Dictionary<long, (int day, int count)> _fixCount = new();

    public bool IsWorldFixBlocked(long owner, string kind) => _fixBlocked.TryGetValue((owner, kind), out var d) && d == _curDay;

    private void QueueWorldFixes(WorldHit hit, int day, long tick)
    {
        if (hit.Fixes == null || hit.Fixes.Count == 0) return;
        string kind = hit.Fixes[0].Kind;
        if (kind == "machine" ? !_o.ReactFastMachine : !_o.ReactAnimalFriendship) return;
        var key = (hit.Owner, kind);
        if (IsWorldFixBlocked(hit.Owner, kind)) return;
        if (_lastWorldFix.TryGetValue(key, out var last) && tick - last <= _o.RevertIneffectiveWindowSeconds * 60L * 2)
        {
            _lastWorldFix[key] = long.MinValue / 2;   // mỗi lần sửa chỉ tính một lần "hiện lại"
            int streak = _fixStreak.GetValueOrDefault(key) + 1;
            _fixStreak[key] = streak;
            if (streak >= Math.Max(1, _o.RevertOverwriteLimit))
            {
                _fixBlocked[key] = day; _fixStreak.Remove(key);
                string who = _names.GetValueOrDefault(hit.Owner) ?? Loc.T("Người chơi", "A player");
                _notices.Add(new TeamAlert(Loc.T($"{who} đã ghi đè lại phần {(kind == "machine" ? "máy" : "vật nuôi")} vừa được sửa (máy họ giữ lại): mod ngừng sửa loại này với họ tới hết ngày game", $"{who} overwrote the {(kind == "machine" ? "machine" : "animal")} fix (their machine keeps it): the mod stops fixing this kind for them until the end of the game day")));
                return;
            }
        }
        var c = _fixCount.GetValueOrDefault(hit.Owner);
        if (c.day != day) c = (day, 0);
        if (c.count >= _o.WorldFixMaxPerDay) return;
        _fixCount[hit.Owner] = (day, c.count + hit.Fixes.Count);
        foreach (var f in hit.Fixes) _worldFixes.Add(new PlannedFix(hit.Owner, _names.GetValueOrDefault(hit.Owner) ?? "", f));
    }

    public List<PlannedFix> TakeWorldFixes() { var l = _worldFixes.ToList(); _worldFixes.Clear(); return l; }

    /// <summary>Lớp mod vừa sửa xong (ít nhất một thứ): dùng để nhận ra máy người chơi áp cheat lại ngay.</summary>
    public void ReportWorldFixed(long owner, string kind, long tick) => _lastWorldFix[(owner, kind)] = tick;
    private readonly Dictionary<long, List<Finding>> _cropFindings = new();
    private readonly List<CropAlert> _cropAlerts = new();
    private readonly Dictionary<long, string> _names = new();

    /// <summary>Cây lớn bất thường mà không quy được cho ai (nhiều người hoặc có host ở đó): lớp mod ghi log và báo host.</summary>
    public List<CropAlert> TakeCropAlerts() { var l = _cropAlerts.ToList(); _cropAlerts.Clear(); return l; }

    /// <summary>Qua ngày hay đang chuyển ngày: cây vừa lớn hợp lệ nên bỏ mốc so sánh.</summary>
    public void NotifyDayTransition() { _crops?.NewDay(); _water?.NewDay(); _cropReverts.Clear(); _cropRevertOverwritten.Clear(); _lostFined.Clear(); }

    private (EnergyTracker energy, FriendshipTracker friend) GetExtra(long id)
    {
        if (!_extra.TryGetValue(id, out var t)) _extra[id] = t = (new EnergyTracker(_o), new FriendshipTracker(_o));
        return t;
    }

    private (SkillTracker skill, MovementTracker move) GetTrackers(long id)
    {
        if (!_trackers.TryGetValue(id, out var t)) _trackers[id] = t = (new SkillTracker(_o), new MovementTracker(_o));
        return t;
    }

    private FarmerLedger GetLedger(long id)
    {
        if (!_ledgers.TryGetValue(id, out var l)) _ledgers[id] = l = new FarmerLedger(_o, _world);
        return l;
    }
}
