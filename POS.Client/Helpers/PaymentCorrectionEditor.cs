using CommunityToolkit.Mvvm.ComponentModel;
using POS.Client.Constants;
using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Helpers;

/// <summary>
/// All the maths of the change window (no UI). The owner's balancing rule, same as Payment &amp; Save:
/// <list type="bullet">
/// <item>A line edited: the difference moves to the other line of its group. With a single line, a second one of
/// the other kind (cash &lt;-&gt; UPI/bank) takes the rest. Credit only shrinks when the typed amount leaves no
/// room for it; it never grows by itself.</item>
/// <item>Credit typed: the lines of the bill group give up, or take back, exactly that amount.</item>
/// </list>
/// Every key press is calculated from the split as it was before the edit began, so half-typed amounts never
/// leave a trace in the other lines.
/// </summary>
public sealed class PaymentCorrectionEditor : ObservableObject
{
    private sealed record Edit(
        object Target, CorrectionGroupEdit Group, IReadOnlyList<(CorrectionLine Line, decimal Amount)> Start)
    {
        /// <summary>The second line this edit added; removed again when nothing is left for it.</summary>
        public CorrectionLine? Added { get; set; }
    }

    private static readonly object CreditTarget = new();

    private readonly CorrectionBillDetail _detail;
    private Edit? _edit;
    private string _creditText = string.Empty;
    private decimal _creditTyped;
    private bool _creditInvalid;

    public PaymentCorrectionEditor(CorrectionBillDetail detail)
    {
        _detail = detail;

        var choices = detail.Accounts.Select(AccountChoice.From).ToList();
        foreach (var leg in detail.Groups.SelectMany(g => g.Legs))
        {
            if (leg.AccountId is { Length: > 0 } id && choices.All(c => c.Id != id))
            {
                var name = leg.AccountName ?? id;
                choices.Add(new AccountChoice(id, name, leg.AccountType, name, null, Selectable: false));
            }
        }
        AccountChoices = choices
            .OrderBy(c => c.IsCash ? 0 : 1)
            .ThenBy(c => string.Equals(c.Type, CashEnums.AccountBank, StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .ToList();

        Groups = detail.Groups.Select(source =>
        {
            var group = new CorrectionGroupEdit(this, source);
            foreach (var leg in source.Legs)
            {
                group.Lines.Add(new CorrectionLine(this, group,
                    AccountChoices.FirstOrDefault(c => c.Id == leg.AccountId),
                    AccountChoice.IsCashType(leg.AccountType), MoneyText.Round(leg.Amount)));
            }
            return group;
        }).ToList();
    }

    /// <summary>Raised after every change, so the owner can refresh the Save button.</summary>
    public event EventHandler? Changed;

    public CorrectionBill Bill => _detail.Bill;
    public IReadOnlyList<CorrectionGroupEdit> Groups { get; }
    public IReadOnlyList<CorrectionLockedReceipt> Locked => _detail.Locked;
    public IReadOnlyList<AccountChoice> AccountChoices { get; }
    public bool CreditEditable => _detail.CreditEditable;
    public string CreditNote => _detail.CreditNote ?? string.Empty;
    public string Notice => _detail.Notice ?? string.Empty;

    private IEnumerable<Account> Usable(bool cash) => _detail.Accounts.Where(a => a.Selectable && a.IsCash == cash);
    private int MaxLegs => Math.Max(1, _detail.MaxLegsPerGroup);
    private decimal LockedTotal => Locked.Sum(l => l.Amount);
    private decimal GroupsTotal => Groups.Sum(g => g.Total);

    public decimal Total => Bill.Total;

    public decimal Paid => CreditEditable
        ? GroupsTotal + LockedTotal
        : Bill.Paid + (GroupsTotal - Groups.Sum(g => g.OriginalAmount));

    public decimal Credit => CreditEditable ? Math.Max(0m, Total - Paid) : Bill.Credit;

    /// <summary>How the bill was paid when the window opened.</summary>
    public string BeforeSummary => Summary(
        _detail.Groups.SelectMany(g => g.Legs).Select(l => (AccountChoice.IsCashType(l.AccountType), l.Amount)),
        Bill.Credit);

    /// <summary>How it will be paid after saving.</summary>
    public string AfterSummary => Summary(
        Groups.SelectMany(g => g.Lines).Select(l => (l.IsCash, l.Amount)), Credit);

    /// <summary>Receipts changed elsewhere count under their tender; those without one stay under Other.</summary>
    private string Summary(IEnumerable<(bool IsCash, decimal Amount)> own, decimal credit)
    {
        var money = own.Concat(Locked.Where(l => l.AccountType != null)
            .Select(l => (AccountChoice.IsCashType(l.AccountType), l.Amount))).ToList();
        var other = Locked.Where(l => l.AccountType == null).Sum(l => l.Amount);

        var parts = new List<string>
        {
            $"Cash ₹{money.Where(m => m.Item1).Sum(m => m.Item2):N2}",
            $"UPI / Bank ₹{money.Where(m => !m.Item1).Sum(m => m.Item2):N2}",
        };
        if (other > 0m) parts.Add($"Other ₹{other:N2}");
        parts.Add($"Credit ₹{credit:N2}");
        return string.Join(" · ", parts);
    }

    /// <summary>The Credit box. Shows the typed text while it is being edited, else the unpaid rest.</summary>
    public string CreditText
    {
        get => _edit?.Target == CreditTarget ? _creditText : MoneyText.Format(Credit);
        set
        {
            if (CreditEditable && value != CreditText) TypeCredit(value ?? string.Empty);
        }
    }

    /// <summary>A box received focus: the next key press starts from the split now on screen.</summary>
    public void BeginEdit()
    {
        if (_edit == null) return;
        _edit = null;
        OnPropertyChanged(nameof(CreditText));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal void TypeAmount(CorrectionLine line, string text)
    {
        var group = line.Group;
        var edit = StartEdit(line, group);
        line.Typed(text);

        // Lines of closed accounts keep what they hold; the difference is shared among the rest.
        var others = edit.Start.Where(s => s.Line != line && !s.Line.IsClosed).ToList();
        var held = edit.Start.Where(s => s.Line != line && s.Line.IsClosed).Sum(s => s.Amount);
        var rest = Math.Max(0m, edit.Start.Sum(s => s.Amount) - held - line.Amount);
        if (others.Count == 0)
            GiveToAddedLine(edit, rest, cash: !line.IsCash);
        else
            Share(others, rest, others.FindIndex(s => s.Line.IsCash != line.IsCash));

        Refresh();
    }

    private void TypeCredit(string text)
    {
        var group = Groups.FirstOrDefault(g => g.Key == PaymentCorrectionConstants.BillGroupKey) ?? Groups.FirstOrDefault();
        if (group == null) return;

        var edit = StartEdit(CreditTarget, group);
        _creditText = text;
        _creditInvalid = !MoneyText.TryRead(text, out _creditTyped);

        var room = Total - LockedTotal - Groups.Where(g => g != group).Sum(g => g.Total);
        var held = edit.Start.Where(s => s.Line.IsClosed).Sum(s => s.Amount);
        var paid = Math.Max(0m, room - held - _creditTyped);
        var start = edit.Start.Where(s => !s.Line.IsClosed).ToList();
        if (start.Count == 0) GiveToAddedLine(edit, paid, cash: true);
        // The first line that holds money takes the change: a bill moved entirely to one tender stays there.
        else Share(start, paid, start.FindIndex(s => s.Amount > 0m));

        Refresh();
    }

    private Edit StartEdit(object target, CorrectionGroupEdit group)
    {
        if (_edit?.Target != target)
            _edit = new Edit(target, group, group.Lines.Select(l => (l, l.Amount)).ToList());
        return _edit;
    }

    /// <summary>Sets the lines to add up to <paramref name="sum"/>; <paramref name="absorber"/> changes first.</summary>
    private static void Share(IReadOnlyList<(CorrectionLine Line, decimal Amount)> lines, decimal sum, int absorber)
    {
        absorber = Math.Max(0, absorber);
        var amounts = lines.Select(l => l.Amount).ToArray();
        var change = sum - amounts.Sum();
        if (change >= 0m) amounts[absorber] += change;
        else
        {
            var excess = -change;
            foreach (var i in Enumerable.Range(0, amounts.Length).OrderBy(i => i == absorber ? 0 : 1))
            {
                var taken = Math.Min(amounts[i], excess);
                amounts[i] -= taken;
                excess -= taken;
            }
        }
        for (var i = 0; i < lines.Count; i++) lines[i].Line.SetAmount(amounts[i]);
    }

    private void GiveToAddedLine(Edit edit, decimal amount, bool cash)
    {
        var lines = edit.Group.Lines;
        if (amount <= 0m)
        {
            if (edit.Added != null) lines.Remove(edit.Added);
            return;
        }
        if (edit.Added == null)
        {
            if (lines.Count >= MaxLegs) return;
            var choice = DefaultChoice(cash, edit.Group);
            if (choice == null) return;
            edit.Added = new CorrectionLine(this, edit.Group, choice, cash, 0m);
        }
        if (!lines.Contains(edit.Added)) lines.Add(edit.Added);
        edit.Added.SetAmount(amount);
    }

    /// <summary>The account a new line starts with: the store's own of that kind, not yet used in the group.</summary>
    private AccountChoice? DefaultChoice(bool cash, CorrectionGroupEdit group)
    {
        var free = Usable(cash).Where(a => group.Lines.All(l => l.Account?.Id != a.Id)).ToList();
        var upi = free.Where(a => string.Equals(a.Type, CashEnums.AccountUpi, StringComparison.OrdinalIgnoreCase)).ToList();
        var account = DepositAccountSelector.Pick(!cash && upi.Count > 0 ? upi : free, null, Bill.StoreId);
        return account == null ? null : AccountChoices.First(c => c.Id == account.Id);
    }

    internal void AccountChanged()
    {
        _edit = null;
        Refresh();
    }

    internal bool CanSplit(CorrectionGroupEdit group) =>
        group.Lines.Count < MaxLegs
        && (CreditEditable || group.OriginalAmount > 0m)
        && (DefaultChoice(true, group) != null || DefaultChoice(false, group) != null);

    internal void Split(CorrectionGroupEdit group)
    {
        if (!CanSplit(group)) return;
        var cash = group.Lines.Count == 0 || !group.Lines[^1].IsCash;
        var choice = DefaultChoice(cash, group) ?? DefaultChoice(!cash, group)!;
        _edit = null;
        group.Lines.Add(new CorrectionLine(this, group, choice, choice.IsCash, 0m));
        Refresh();
    }

    /// <summary>What "All Cash" / "All UPI-Bank" moves: the paid amount, or the open amount of an unpaid card.</summary>
    private decimal Movable(CorrectionGroupEdit group)
    {
        if (!CreditEditable) return group.OriginalAmount;
        if (group.Total > 0m) return group.Total;
        return Math.Max(0m, Total - LockedTotal - GroupsTotal);
    }

    internal bool CanMoveAll(CorrectionGroupEdit group, bool cash) =>
        Movable(group) > 0m && Usable(cash).Any();

    internal void MoveAll(CorrectionGroupEdit group, bool cash)
    {
        if (!CanMoveAll(group, cash)) return;
        var amount = Movable(group);
        var keep = group.Lines.FirstOrDefault(l => l.Account is { Selectable: true } && l.IsCash == cash);
        var choice = keep?.Account;
        if (choice == null)
        {
            // Every account of the kind may be offered: the other lines of the group are about to go.
            var account = DepositAccountSelector.Pick(
                Usable(cash).OrderBy(a => a.Type == CashEnums.AccountUpi ? 0 : 1).ToList(), null, Bill.StoreId)!;
            choice = AccountChoices.First(c => c.Id == account.Id);
        }

        _edit = null;
        keep ??= new CorrectionLine(this, group, choice, cash, 0m);
        for (var i = group.Lines.Count - 1; i >= 0; i--)
            if (group.Lines[i] != keep) group.Lines.RemoveAt(i);
        if (group.Lines.Count == 0) group.Lines.Add(keep);
        keep.SetAmount(amount);
        Refresh();
    }

    internal void Remove(CorrectionLine line)
    {
        var group = line.Group;
        _edit = null;
        group.Lines.Remove(line);
        var open = group.Lines.Where(l => !l.IsClosed).ToList();
        if (line.Amount > 0m && open.Count > 0)
        {
            var taker = open.FirstOrDefault(l => l.IsCash != line.IsCash) ?? open[0];
            taker.SetAmount(taker.Amount + line.Amount);
        }
        Refresh();
    }

    private static IEnumerable<CorrectionLine> Paying(CorrectionGroupEdit group) => group.Lines.Where(l => l.Amount > 0m);

    public bool HasChanges => Groups.Any(group =>
    {
        var before = ByAccount(group.Source.Legs.Select(l => (l.AccountId, l.Amount)));
        var after = ByAccount(Paying(group).Select(l => (l.Account?.Id, l.Amount)));
        return before.Count != after.Count
               || before.Any(kv => !after.TryGetValue(kv.Key, out var amount) || amount != kv.Value);
    });

    private static Dictionary<string, decimal> ByAccount(IEnumerable<(string? Id, decimal Amount)> legs) =>
        legs.Where(l => l.Amount > 0m)
            .GroupBy(l => l.Id ?? string.Empty)
            .ToDictionary(g => g.Key, g => MoneyText.Round(g.Sum(l => l.Amount)));

    /// <summary>Balance change per account: money received counts new - old, money paid out old - new.</summary>
    public IReadOnlyList<AccountImpact> Impacts
    {
        get
        {
            var sign = Bill.Direction == PaymentCorrectionConstants.DirectionOut ? -1m : 1m;
            var changes = new Dictionary<string, decimal>();
            void Add(string? id, decimal amount)
            {
                if (!string.IsNullOrEmpty(id)) changes[id] = changes.GetValueOrDefault(id) + amount;
            }
            foreach (var group in Groups)
            {
                foreach (var leg in group.Source.Legs) Add(leg.AccountId, -leg.Amount);
                foreach (var line in Paying(group)) Add(line.Account?.Id, line.Amount);
            }

            return AccountChoices
                .Where(c => changes.GetValueOrDefault(c.Id) != 0m)
                .Select(c => new AccountImpact(c.Name, sign * changes[c.Id], c.Balance + sign * changes[c.Id]))
                .ToList();
        }
    }

    /// <summary>Why the change cannot be saved (the reason is checked by the window); null when it can.</summary>
    public string? Problem()
    {
        foreach (var group in Groups)
            if (group.Lines.Any(l => l.IsInvalid))
                return $"{group.Label}: enter a valid amount (not negative, at most 2 decimals).";

        if (_edit?.Target == CreditTarget)
        {
            if (_creditInvalid) return "Credit: enter a valid amount (not negative, at most 2 decimals).";
            if (_creditTyped != Credit) return $"Credit cannot be {_creditTyped:N2} here; it can be {Credit:N2}.";
        }

        foreach (var group in Groups)
        {
            var paying = Paying(group).ToList();
            var missing = paying.FirstOrDefault(l => l.Account == null);
            if (missing != null) return $"{group.Label}: choose the account for ₹{missing.Amount:N2}.";

            var twice = paying.GroupBy(l => l.Account!.Id).FirstOrDefault(g => g.Count() > 1);
            if (twice != null) return $"{group.Label}: {twice.First().Account!.Name} is used in two lines.";

            // An account that may no longer be used can only keep exactly what it already holds.
            var closed = paying.FirstOrDefault(l => !l.Account!.Selectable
                && !group.Source.Legs.Any(o => o.AccountId == l.Account.Id && o.Amount == l.Amount));
            if (closed != null)
            {
                var held = group.Source.Legs.FirstOrDefault(o => o.AccountId == closed.Account!.Id)?.Amount;
                return $"{group.Label}: {closed.Account!.Name} can no longer be used for a new amount. "
                       + (held is { } amount ? $"Keep ₹{amount:N2} or remove the line." : "Choose another account.");
            }

            if (paying.Count > MaxLegs)
                return MaxLegs == 1
                    ? $"{group.Label}: only one account is allowed here."
                    : $"{group.Label}: at most {MaxLegs} accounts are allowed.";

            if (!CreditEditable && group.Total != group.OriginalAmount)
                return $"{group.Label} must stay ₹{group.OriginalAmount:N2} (now ₹{group.Total:N2}).";
        }

        if (CreditEditable && GroupsTotal + LockedTotal > Total)
            return $"Paid is ₹{GroupsTotal + LockedTotal - Total:N2} more than the bill total.";

        return HasChanges ? null : "Nothing has been changed yet.";
    }

    public SavePaymentCorrectionRequest BuildRequest(string reason) => new()
    {
        Version = _detail.Version,
        Reason = reason.Trim(),
        Groups = Groups.Select(group => new CorrectionGroupRequest
        {
            Key = group.Key,
            Legs = Paying(group)
                .Where(l => l.Account != null)
                .Select(l => new CorrectionLegRequest { AccountId = l.Account!.Id, Amount = l.Amount })
                .ToList(),
        }).ToList(),
    };

    private void Refresh()
    {
        foreach (var group in Groups) group.Refresh();
        OnPropertyChanged(nameof(Paid));
        OnPropertyChanged(nameof(Credit));
        OnPropertyChanged(nameof(CreditText));
        OnPropertyChanged(nameof(Impacts));
        OnPropertyChanged(nameof(AfterSummary));
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
