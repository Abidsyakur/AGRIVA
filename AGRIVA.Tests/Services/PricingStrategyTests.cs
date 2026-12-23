using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using AGRIVA.Services;

namespace AGRIVA.Tests.Services
{
    [TestClass]
    public class PricingStrategyTests
    {
        private readonly IPricingStrategy strategy = new PercentagePenaltyPricingStrategy();

        [TestMethod]
        public void GradeA_UsesZeroPercentPenalty()
        {
            Assert.AreEqual(150m, strategy.CalculateTotal(1.5m, 100m, 0m));
        }

        [TestMethod]
        public void GradeB_UsesFivePercentPenalty()
        {
            Assert.AreEqual(143m, strategy.CalculateTotal(1.5m, 100m, 5m));
        }

        [TestMethod]
        public void GradeC_UsesTenPercentPenalty()
        {
            Assert.AreEqual(135m, strategy.CalculateTotal(1.5m, 100m, 10m));
        }

        [TestMethod]
        public void Midpoint_IsRoundedAwayFromZero()
        {
            Assert.AreEqual(143m, strategy.CalculateTotal(1.5m, 100m, 5m));
        }

        [TestMethod]
        public void PreviewCalculation_UsesSameDecimalStrategyAsFinalSave()
        {
            decimal preview = strategy.CalculateTotal(1.005m, 100m, 5m);
            decimal saved = strategy.CalculateTotal(1.005m, 100m, 5m);

            Assert.AreEqual(95m, preview);
            Assert.AreEqual(saved, preview);
        }

        [TestMethod]
        public void PriceFreshness_OnlyTreatsCurrentCalendarDateAsUpdatedToday()
        {
            DateTime today = new DateTime(2026, 12, 23, 18, 30, 0);

            Assert.IsTrue(PricingFreshness.IsUpdatedToday(today.AddHours(-8), today));
            Assert.IsFalse(PricingFreshness.IsUpdatedToday(today.AddDays(-1), today));
            Assert.IsFalse(PricingFreshness.IsUpdatedToday(today.AddDays(1), today));
            Assert.IsFalse(PricingFreshness.IsUpdatedToday(null, today));
        }
    }
}
