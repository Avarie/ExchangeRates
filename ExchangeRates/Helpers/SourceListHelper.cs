using ExchangeRates.Resources;

namespace ExchangeRates.Helpers
{
    public static class SourceListHelper
    {
        public const string MonoBank = "MonoBank";
        public const string NBU = "NBU";
        public const string PrivatBankCash = "PrivatBank Cash";
        public const string PrivatBankCashLess = "PrivatBank CashLess";
        public const string ObmenkaRetail = "Obmenka Retail";
        public const string ObmenkaWholesale = "Obmenka Wholesale";
        public const string InvestingCom = "Investing.Com";
        public const string Pumb = "PUMB";
        public const string WhiteBit = "WhiteBIT";
        public const string IfsKyiv = "IFS Kyiv";
        public const string IfsLviv = "IFS Lviv";
        public const string Wise = "Wise";

        public static string GetTitle(string dbName) => dbName switch
        {
            NBU => Str.SourceTitle_NBU,
            PrivatBankCash => Str.SourceTitle_PrivatBankCash,
            PrivatBankCashLess => Str.SourceTitle_PrivatBankCashLess,
            ObmenkaRetail => Str.SourceTitle_ObmenkaRetail,
            ObmenkaWholesale => Str.SourceTitle_ObmenkaWholesale,
            InvestingCom => Str.SourceTitle_InvestingCom,
            MonoBank => Str.SourceTitle_MonoBank,
            Pumb => Str.SourceTitle_Pumb,
            WhiteBit => Str.SourceTitle_WhiteBit,
            IfsKyiv => Str.SourceTitle_IfsKyiv,
            IfsLviv => Str.SourceTitle_IfsLviv,
            Wise => Str.SourceTitle_Wise
        };
    }
}