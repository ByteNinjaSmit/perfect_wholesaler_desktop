namespace POS.Client.Constants;

/// <summary>Reports ▸ Credit Statement: endpoints, query values and on-screen wording.</summary>
public static class CreditStatementConstants
{
    public const string NavKey = "CreditStatement";
    public const string Title = "Credit Statement";
    public const string Endpoint = "reports/credit-statement";

    // Account kinds (server "kind"); History is a tab of the screen, not a kind.
    public const string KindAll = "all";
    public const string KindCustomer = "customer";
    public const string KindFranchise = "franchise";
    public const string KindSupplier = "supplier";
    public const string KindStaff = "staff";
    public const string KindExpense = "expense";
    public const string TabHistory = "history";
    public const string TabStats = "stats";

    public static readonly IReadOnlyList<string> AccountKinds =
        new[] { KindCustomer, KindFranchise, KindSupplier, KindStaff, KindExpense };

    public const string DirectionAll = "all";
    public const string Receivable = "receivable";
    public const string Payable = "payable";

    public const string StatusOpen = "open";
    public const string StatusSettled = "settled";
    public const string StatusAll = "all";

    public const string SortOutstanding = "outstanding";
    public const string SortOldest = "oldest";
    public const string SortName = "name";
    public const string SortLastPayment = "lastPayment";

    public const string FlowAll = "all";
    public const string FlowIn = "in";
    public const string FlowOut = "out";

    /// <summary>Wholesale customer bills: they settle under the Warehouse Sales permission.</summary>
    public const string WarehouseKeyPrefix = "warehouse~";

    /// <summary>Id of the old balance line among a branch's unpaid bills.</summary>
    public const string OldBalanceBillId = "old-balance";

    public const decimal MoneyEpsilon = 0.005m;
    public const string Dash = "-";

    // Labels
    public const string CustomerType = "Customer";
    public const string FranchiseType = "Franchise";
    public const string HeadOfficeType = "Head Office";
    public const string SupplierType = "Supplier";
    public const string StaffType = "Staff";
    public const string ExpenseType = "Expense";

    public const string AllTab = "All";
    public const string CustomersTab = "Customers";
    public const string SuppliersTab = "Suppliers";
    public const string StaffTab = "Staff";
    public const string ExpensesTab = "Expenses & Others";
    public const string HistoryTab = "History";
    public const string StatsTab = "Stats";

    public const string ReceiveLabel = "Receive";
    public const string PayLabel = "Pay";
    public const string RefundLabel = "Refund";
    public const string StatementLabel = "Statement";

    public const string CentralStore = "Central";
    public const string WarehouseStore = "Warehouse";

    // Messages
    public const string NothingOutstandingEmpty = "Nothing outstanding here";
    public const string NoAccountsEmpty = "No accounts found";
    public const string NoHistoryEmpty = "No money moved in this period";
    public const string SelectAccountHint = "Select an account to see its bills and payments.";
    public const string LoadingDetail = "Loading…";
    public const string NoItems = "No bills or items.";
    public const string NoPayments = "No payments yet.";
    public const string NothingOutstandingMessage = "Nothing is outstanding on this account.";
    public const string RangeOrderMessage = "The From date cannot be after the To date.";
    public const string EarlierYearMessage =
        "This branch has unpaid bills from {0}. They are received first. Press Receive again afterwards for the newer bills.";

    public const string ReceiveCustomerTitle = "Receive from ";
    public const string PaySupplierTitle = "Pay Supplier";
    public const string CustomerStatementTitle = "Customer Statement - ";
    public const string SupplierStatementTitle = "Supplier Statement - ";
    public const string CustomerOutstandingCaption = "Outstanding to receive from the customer";
    public const string CustomerTotalCaption = "Total billed on credit: Rs. ";
    public const string CustomerPaidCaption = "Already received: Rs. ";
}
