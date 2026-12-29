using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.ViewModels.Reports;

/// <summary>A window the Credit Statement view has to open. The view only constructs it; the rules live in <see cref="CreditStatementActions"/>.</summary>
public abstract record CreditWindowRequest;

/// <summary>Shared Cash / UPI / Bank settlement window (customer receive, supplier pay).</summary>
public sealed record SettlementWindowRequest(SaleSettlementViewModel Settlement, string Title) : CreditWindowRequest;

public sealed record BranchReceiveRequest(BranchReceiveViewModel ViewModel) : CreditWindowRequest;

public sealed record StaffSettleRequest(
    IStaffSettlementService Service, ICashBankService CashBank, StaffBalance Staff, bool ReceiveMode) : CreditWindowRequest;

public sealed record ExpenseSettleRequest(
    IExpenseService Expenses, ICashBankService CashBank, ExpenseAccount Account, bool RefundMode) : CreditWindowRequest;

public sealed record PartyStatementRequest(
    string PartyId, string Name, string Mobile, bool Supplier, string Title) : CreditWindowRequest;

public sealed record BranchStatementRequest(BranchStatementViewModel ViewModel) : CreditWindowRequest;

public sealed record ExpenseStatementRequest(
    IExpenseService Expenses, ICashBankService CashBank, ExpenseAccount Account, bool CanCreate, bool CanDelete) : CreditWindowRequest;

/// <summary>Full-size bills and payments of one account (View / double-click).</summary>
public sealed record AccountDetailRequest(CreditAccountDetailState Detail) : CreditWindowRequest;
