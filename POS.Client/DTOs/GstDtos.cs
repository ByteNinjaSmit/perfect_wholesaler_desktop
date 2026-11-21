using System.Text.Json.Serialization;

namespace POS.Client.DTOs;

public class GstQuery
{
    public string PeriodType { get; set; } = "month";
    public string Period { get; set; } = string.Empty;
    public string GstinScope { get; set; } = "business";
    public string? StoreId { get; set; }
    public string? Fy { get; set; }
}

public class GstPeriodItem
{
    [JsonPropertyName("fp")]         public string Fp { get; set; } = string.Empty;
    [JsonPropertyName("label")]      public string Label { get; set; } = string.Empty;
    [JsonPropertyName("from")]       public string From { get; set; } = string.Empty;
    [JsonPropertyName("to")]         public string To { get; set; } = string.Empty;
    [JsonPropertyName("periodType")] public string PeriodType { get; set; } = "month";
    [JsonPropertyName("period")]     public string Period { get; set; } = string.Empty;
    [JsonPropertyName("fy")]         public string Fy { get; set; } = string.Empty;

    public override string ToString() => Label;
}

public class GstReportMeta
{
    [JsonPropertyName("gstin")]            public string Gstin { get; set; } = string.Empty;
    [JsonPropertyName("legalName")]        public string LegalName { get; set; } = string.Empty;
    [JsonPropertyName("fp")]               public string Fp { get; set; } = string.Empty;
    [JsonPropertyName("from")]             public string From { get; set; } = string.Empty;
    [JsonPropertyName("to")]               public string To { get; set; } = string.Empty;
    [JsonPropertyName("periodType")]       public string PeriodType { get; set; } = string.Empty;
    [JsonPropertyName("period")]           public string Period { get; set; } = string.Empty;
    [JsonPropertyName("scope")]            public string Scope { get; set; } = "business";
    [JsonPropertyName("storeId")]          public string? StoreId { get; set; }
    [JsonPropertyName("storeName")]        public string? StoreName { get; set; }
    [JsonPropertyName("isFilingScope")]    public bool IsFilingScope { get; set; }
    [JsonPropertyName("registrationType")] public string RegistrationType { get; set; } = "regular";
    [JsonPropertyName("generatedAt")]      public string GeneratedAt { get; set; } = string.Empty;
}

public class GstReconciliation
{
    [JsonPropertyName("draftsExcludedCount")] public int DraftsExcludedCount { get; set; }
    [JsonPropertyName("draftsTaxable")]       public decimal DraftsTaxable { get; set; }
    [JsonPropertyName("invoiceTxval")]        public decimal InvoiceTxval { get; set; }
    [JsonPropertyName("creditNoteTxval")]     public decimal CreditNoteTxval { get; set; }
    [JsonPropertyName("netTxval")]            public decimal NetTxval { get; set; }
}

public class GstWarningCounts
{
    [JsonPropertyName("error")]   public int Error { get; set; }
    [JsonPropertyName("warning")] public int Warning { get; set; }
    [JsonPropertyName("info")]    public int Info { get; set; }

    [JsonIgnore] public int Total => Error + Warning + Info;
}

public class GstTableTotals
{
    [JsonPropertyName("count")]  public int Count { get; set; }
    [JsonPropertyName("invVal")] public decimal InvVal { get; set; }
    [JsonPropertyName("txval")]  public decimal Txval { get; set; }
    [JsonPropertyName("iamt")]   public decimal Iamt { get; set; }
    [JsonPropertyName("camt")]   public decimal Camt { get; set; }
    [JsonPropertyName("samt")]   public decimal Samt { get; set; }
    [JsonPropertyName("csamt")]  public decimal Csamt { get; set; }

    [JsonIgnore] public decimal TotalTax => Iamt + Camt + Samt + Csamt;
}

public class Gstr1TableTotals
{
    [JsonPropertyName("b2b")]   public GstTableTotals B2b { get; set; } = new();
    [JsonPropertyName("b2cl")]  public GstTableTotals B2cl { get; set; } = new();
    [JsonPropertyName("b2cs")]  public GstTableTotals B2cs { get; set; } = new();
    [JsonPropertyName("cdnr")]  public GstTableTotals Cdnr { get; set; } = new();
    [JsonPropertyName("cdnur")] public GstTableTotals Cdnur { get; set; } = new();
    [JsonPropertyName("exemp")] public GstTableTotals Exemp { get; set; } = new();
    [JsonPropertyName("hsn")]   public GstTableTotals Hsn { get; set; } = new();
    [JsonPropertyName("docs")]  public GstTableTotals Docs { get; set; } = new();
}

public class GstSummaryResponse
{
    [JsonPropertyName("meta")]           public GstReportMeta Meta { get; set; } = new();
    [JsonPropertyName("tables")]         public Gstr1TableTotals Tables { get; set; } = new();
    [JsonPropertyName("warningCounts")]  public GstWarningCounts WarningCounts { get; set; } = new();
    [JsonPropertyName("reconciliation")] public GstReconciliation Reconciliation { get; set; } = new();
}

public class GstWarning
{
    [JsonPropertyName("code")]     public string Code { get; set; } = string.Empty;
    [JsonPropertyName("severity")] public string Severity { get; set; } = "info";
    [JsonPropertyName("docType")]  public string DocType { get; set; } = string.Empty;
    [JsonPropertyName("docId")]    public string DocId { get; set; } = string.Empty;
    [JsonPropertyName("docNo")]    public string DocNo { get; set; } = string.Empty;
    [JsonPropertyName("field")]    public string Field { get; set; } = string.Empty;
    [JsonPropertyName("message")]  public string Message { get; set; } = string.Empty;

    [JsonIgnore] public bool IsError => string.Equals(Severity, "error", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore] public bool IsWarning => string.Equals(Severity, "warning", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore] public bool IsInfo => string.Equals(Severity, "info", StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public string SeverityBadge => IsError ? "🔴 Error" : IsWarning ? "⚠️ Warning" : "ℹ️ Info";
}

public class GstWarningsResponse
{
    [JsonPropertyName("success")]    public bool Success { get; set; }
    [JsonPropertyName("message")]    public string Message { get; set; } = string.Empty;
    [JsonPropertyName("data")]       public List<GstWarning> Data { get; set; } = new();
    [JsonPropertyName("pagination")] public PaginationMeta Pagination { get; set; } = new();
    [JsonPropertyName("counts")]     public GstWarningCounts Counts { get; set; } = new();
}

// ── GSTR-1 Table Rows ────────────────────────────────────────────────────────

public class GstDocRowBase
{
    [JsonPropertyName("pos")]          public string Pos { get; set; } = string.Empty;
    [JsonPropertyName("posName")]      public string PosName { get; set; } = string.Empty;
    [JsonPropertyName("rate")]         public decimal Rate { get; set; }
    [JsonPropertyName("taxableValue")] public decimal TaxableValue { get; set; }
    [JsonPropertyName("iamt")]         public decimal Iamt { get; set; }
    [JsonPropertyName("camt")]         public decimal Camt { get; set; }
    [JsonPropertyName("samt")]         public decimal Samt { get; set; }
    [JsonPropertyName("cess")]         public decimal Cess { get; set; }

    [JsonIgnore] public decimal TotalTax => Iamt + Camt + Samt + Cess;
}

public class GstB2bRow : GstDocRowBase
{
    [JsonPropertyName("ctin")]          public string Ctin { get; set; } = string.Empty;
    [JsonPropertyName("receiverName")]  public string ReceiverName { get; set; } = string.Empty;
    [JsonPropertyName("invoiceNo")]     public string InvoiceNo { get; set; } = string.Empty;
    [JsonPropertyName("invoiceDate")]   public string InvoiceDate { get; set; } = string.Empty;
    [JsonPropertyName("invoiceValue")]  public decimal InvoiceValue { get; set; }
    [JsonPropertyName("reverseCharge")] public string ReverseCharge { get; set; } = "N";
    [JsonPropertyName("invoiceType")]   public string InvoiceType { get; set; } = "Regular";
}

public class GstB2clRow : GstDocRowBase
{
    [JsonPropertyName("invoiceNo")]    public string InvoiceNo { get; set; } = string.Empty;
    [JsonPropertyName("invoiceDate")]  public string InvoiceDate { get; set; } = string.Empty;
    [JsonPropertyName("invoiceValue")] public decimal InvoiceValue { get; set; }
}

public class GstB2csRow : GstDocRowBase
{
    [JsonPropertyName("type")]       public string Type { get; set; } = "OE";
    [JsonPropertyName("supplyType")] public string SupplyType { get; set; } = string.Empty;
}

public class GstCdnrRow : GstDocRowBase
{
    [JsonPropertyName("ctin")]           public string Ctin { get; set; } = string.Empty;
    [JsonPropertyName("receiverName")]   public string ReceiverName { get; set; } = string.Empty;
    [JsonPropertyName("noteNo")]         public string NoteNo { get; set; } = string.Empty;
    [JsonPropertyName("noteDate")]       public string NoteDate { get; set; } = string.Empty;
    [JsonPropertyName("noteType")]       public string NoteType { get; set; } = "C";
    [JsonPropertyName("noteValue")]      public decimal NoteValue { get; set; }
    [JsonPropertyName("reverseCharge")]  public string ReverseCharge { get; set; } = "N";
    [JsonPropertyName("noteSupplyType")] public string NoteSupplyType { get; set; } = "Regular";
}

public class GstCdnurRow : GstDocRowBase
{
    [JsonPropertyName("urType")]    public string UrType { get; set; } = "B2CL";
    [JsonPropertyName("noteNo")]    public string NoteNo { get; set; } = string.Empty;
    [JsonPropertyName("noteDate")]  public string NoteDate { get; set; } = string.Empty;
    [JsonPropertyName("noteType")]  public string NoteType { get; set; } = "C";
    [JsonPropertyName("noteValue")] public decimal NoteValue { get; set; }
}

public class GstNilRow
{
    [JsonPropertyName("supplyType")]   public string SupplyType { get; set; } = string.Empty;
    [JsonPropertyName("description")]  public string Description { get; set; } = string.Empty;
    [JsonPropertyName("nilAmount")]    public decimal NilAmount { get; set; }
    [JsonPropertyName("exemptAmount")] public decimal ExemptAmount { get; set; }
    [JsonPropertyName("nonGstAmount")] public decimal NonGstAmount { get; set; }

    [JsonIgnore] public decimal TotalAmount => NilAmount + ExemptAmount + NonGstAmount;
}

public class DocsIssuedRow
{
    [JsonPropertyName("nature")]   public string Nature { get; set; } = string.Empty;
    [JsonPropertyName("docNum")]   public int DocNum { get; set; }
    [JsonPropertyName("series")]   public string Series { get; set; } = string.Empty;
    [JsonPropertyName("from")]     public string From { get; set; } = string.Empty;
    [JsonPropertyName("to")]       public string To { get; set; } = string.Empty;
    [JsonPropertyName("totnum")]   public int Totnum { get; set; }
    [JsonPropertyName("cancel")]   public int Cancel { get; set; }
    [JsonPropertyName("netIssue")] public int NetIssue { get; set; }
}

public class HsnRow
{
    [JsonPropertyName("hsn")]   public string Hsn { get; set; } = string.Empty;
    [JsonPropertyName("desc")]  public string Desc { get; set; } = string.Empty;
    [JsonPropertyName("uqc")]   public string Uqc { get; set; } = "OTH";
    [JsonPropertyName("rate")]  public decimal Rate { get; set; }
    [JsonPropertyName("qty")]   public decimal Qty { get; set; }
    [JsonPropertyName("txval")] public decimal Txval { get; set; }
    [JsonPropertyName("iamt")]  public decimal Iamt { get; set; }
    [JsonPropertyName("camt")]  public decimal Camt { get; set; }
    [JsonPropertyName("samt")]  public decimal Samt { get; set; }
    [JsonPropertyName("csamt")] public decimal Csamt { get; set; }
    [JsonPropertyName("total")] public decimal Total { get; set; }

    [JsonIgnore] public decimal TotalTax => Iamt + Camt + Samt + Csamt;
}

// ── GSTR-3B Models ──────────────────────────────────────────────────────────

public class GstAmounts
{
    [JsonPropertyName("txval")] public decimal Txval { get; set; }
    [JsonPropertyName("iamt")]  public decimal Iamt { get; set; }
    [JsonPropertyName("camt")]  public decimal Camt { get; set; }
    [JsonPropertyName("samt")]  public decimal Samt { get; set; }
    [JsonPropertyName("csamt")] public decimal Csamt { get; set; }

    [JsonIgnore] public decimal TotalTax => Iamt + Camt + Samt + Csamt;
}

public class Gstr3bPosRow
{
    [JsonPropertyName("pos")]     public string Pos { get; set; } = string.Empty;
    [JsonPropertyName("posName")] public string PosName { get; set; } = string.Empty;
    [JsonPropertyName("txval")]   public decimal Txval { get; set; }
    [JsonPropertyName("iamt")]    public decimal Iamt { get; set; }
}

public class Gstr3bInwardNil
{
    [JsonPropertyName("nilExempt")] public decimal NilExempt { get; set; }
    [JsonPropertyName("nonGst")]    public decimal NonGst { get; set; }
}

public class Gstr3bTaxHeads
{
    [JsonPropertyName("iamt")]  public decimal Iamt { get; set; }
    [JsonPropertyName("camt")]  public decimal Camt { get; set; }
    [JsonPropertyName("samt")]  public decimal Samt { get; set; }
    [JsonPropertyName("csamt")] public decimal Csamt { get; set; }

    [JsonIgnore] public decimal Total => Iamt + Camt + Samt + Csamt;
}

public class Gstr3bSetOff
{
    [JsonPropertyName("outputTax")]        public Gstr3bTaxHeads OutputTax { get; set; } = new();
    [JsonPropertyName("rcmTax")]           public Gstr3bTaxHeads RcmTax { get; set; } = new();
    [JsonPropertyName("totalLiability")]   public Gstr3bTaxHeads TotalLiability { get; set; } = new();
    [JsonPropertyName("itcAvailable")]     public Gstr3bTaxHeads ItcAvailable { get; set; } = new();
    [JsonPropertyName("itcUsed")]          public Gstr3bTaxHeads ItcUsed { get; set; } = new();
    [JsonPropertyName("cashPayable")]      public Gstr3bTaxHeads CashPayable { get; set; } = new();
    [JsonPropertyName("itcCarryForward")]  public Gstr3bTaxHeads ItcCarryForward { get; set; } = new();
}

public class Gstr3bSection31
{
    [JsonPropertyName("a")] public GstAmounts A { get; set; } = new();
    [JsonPropertyName("b")] public GstAmounts B { get; set; } = new();
    [JsonPropertyName("c")] public GstAmounts C { get; set; } = new();
    [JsonPropertyName("d")] public GstAmounts D { get; set; } = new();
    [JsonPropertyName("e")] public GstAmounts E { get; set; } = new();
}

public class Gstr3bSection4
{
    [JsonPropertyName("A3")]  public GstAmounts A3 { get; set; } = new();
    [JsonPropertyName("A5")]  public GstAmounts A5 { get; set; } = new();
    [JsonPropertyName("B2")]  public GstAmounts B2 { get; set; } = new();
    [JsonPropertyName("D")]   public GstAmounts D { get; set; } = new();
    [JsonPropertyName("net")] public GstAmounts Net { get; set; } = new();
}

public class Gstr3bSection5
{
    [JsonPropertyName("inter")] public Gstr3bInwardNil Inter { get; set; } = new();
    [JsonPropertyName("intra")] public Gstr3bInwardNil Intra { get; set; } = new();
}

public class Gstr3bSections
{
    [JsonPropertyName("3.1")] public Gstr3bSection31 Section31 { get; set; } = new();
    [JsonPropertyName("3.2")] public List<Gstr3bPosRow> Section32 { get; set; } = new();
    [JsonPropertyName("4")]   public Gstr3bSection4 Section4 { get; set; } = new();
    [JsonPropertyName("5")]   public Gstr3bSection5 Section5 { get; set; } = new();
    [JsonPropertyName("6.1")] public Gstr3bSetOff Section61 { get; set; } = new();
}

public class Gstr3bOptions
{
    [JsonPropertyName("rcmEnabled")]    public bool RcmEnabled { get; set; }
    [JsonPropertyName("netDebitNotes")] public bool NetDebitNotes { get; set; }
}

public class Gstr3bReport
{
    [JsonPropertyName("meta")]          public GstReportMeta Meta { get; set; } = new();
    [JsonPropertyName("sections")]      public Gstr3bSections Sections { get; set; } = new();
    [JsonPropertyName("options")]       public Gstr3bOptions Options { get; set; } = new();
    [JsonPropertyName("warningCounts")] public GstWarningCounts WarningCounts { get; set; } = new();
    [JsonPropertyName("warnings")]      public List<GstWarning> Warnings { get; set; } = new();
}

// ── E-Way Bill Models ───────────────────────────────────────────────────────

public class EwayParty
{
    [JsonPropertyName("gstin")]        public string Gstin { get; set; } = string.Empty;
    [JsonPropertyName("name")]         public string Name { get; set; } = string.Empty;
    [JsonPropertyName("addr1")]        public string Addr1 { get; set; } = string.Empty;
    [JsonPropertyName("addr2")]        public string Addr2 { get; set; } = string.Empty;
    [JsonPropertyName("place")]        public string Place { get; set; } = string.Empty;
    [JsonPropertyName("pincode")]      public string Pincode { get; set; } = string.Empty;
    [JsonPropertyName("stateCode")]    public string StateCode { get; set; } = string.Empty;
    [JsonPropertyName("actStateCode")] public string ActStateCode { get; set; } = string.Empty;
}

public class EwayCandidate
{
    [JsonPropertyName("invoiceId")]    public string InvoiceId { get; set; } = string.Empty;
    [JsonPropertyName("source")]       public string Source { get; set; } = string.Empty;
    [JsonPropertyName("docNo")]        public string DocNo { get; set; } = string.Empty;
    [JsonPropertyName("docDate")]      public string DocDate { get; set; } = string.Empty;
    [JsonPropertyName("partyName")]    public string PartyName { get; set; } = string.Empty;
    [JsonPropertyName("toGstin")]      public string ToGstin { get; set; } = string.Empty;
    [JsonPropertyName("supplyType")]   public string SupplyType { get; set; } = string.Empty;
    [JsonPropertyName("totInvValue")]  public decimal TotInvValue { get; set; }
    [JsonPropertyName("taxableValue")] public decimal TaxableValue { get; set; }
    [JsonPropertyName("threshold")]    public decimal Threshold { get; set; }
    [JsonPropertyName("from")]         public EwayParty From { get; set; } = new();
    [JsonPropertyName("to")]           public EwayParty To { get; set; } = new();
    [JsonPropertyName("missing")]      public List<string> Missing { get; set; } = new();

    [JsonIgnore] public bool IsSelected { get; set; }
    [JsonIgnore] public bool HasMissing => Missing != null && Missing.Count > 0;
    [JsonIgnore] public string MissingText => HasMissing ? string.Join(", ", Missing) : "Ready";
}

public class EwayThresholds
{
    [JsonPropertyName("interMin")] public decimal InterMin { get; set; } = 50000;
    [JsonPropertyName("intraMin")] public decimal IntraMin { get; set; } = 50000;
}

public class EwayCandidatesResponse
{
    [JsonPropertyName("success")]    public bool Success { get; set; }
    [JsonPropertyName("message")]    public string Message { get; set; } = string.Empty;
    [JsonPropertyName("data")]       public List<EwayCandidate> Data { get; set; } = new();
    [JsonPropertyName("pagination")] public PaginationMeta Pagination { get; set; } = new();
    [JsonPropertyName("thresholds")] public EwayThresholds Thresholds { get; set; } = new();
}

public class EwayTransportDefaults
{
    [JsonPropertyName("transporterId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TransporterId { get; set; }

    [JsonPropertyName("transporterName")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TransporterName { get; set; }

    [JsonPropertyName("transMode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TransMode { get; set; } = "1";

    [JsonPropertyName("transDistance")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? TransDistance { get; set; }

    [JsonPropertyName("vehicleNo")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? VehicleNo { get; set; }

    [JsonPropertyName("vehicleType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? VehicleType { get; set; } = "R";

    [JsonPropertyName("transDocNo")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TransDocNo { get; set; }

    [JsonPropertyName("transDocDate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TransDocDate { get; set; }
}

public class EwayJsonRequestBody
{
    [JsonPropertyName("invoiceIds")]
    public List<string> InvoiceIds { get; set; } = new();

    [JsonPropertyName("defaults")]
    public EwayTransportDefaults Defaults { get; set; } = new();

    [JsonPropertyName("overrides")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, EwayTransportDefaults>? Overrides { get; set; }
}
