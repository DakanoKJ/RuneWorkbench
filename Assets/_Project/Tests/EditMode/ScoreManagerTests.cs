using NUnit.Framework;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Scoring;

namespace RuneWorkbench.Tests
{
    public sealed class ScoreManagerTests
    {
        private TestAssets _assets;

        [SetUp]
        public void SetUp()
        {
            _assets = new TestAssets();
        }

        [TearDown]
        public void TearDown()
        {
            _assets.Dispose();
        }

        [Test]
        public void ApplyFailure_СнимаетРепутациюИНаНулеДаётGameOver()
        {
            GameBalanceData balance = _assets.Balance(reputation: 2);
            ScoreManager score = new ScoreManager(balance);

            int gameOverCount = 0;
            score.GameOver += () => gameOverCount++;

            score.ApplyFailure();
            Assert.That(score.Reputation, Is.EqualTo(1));
            Assert.That(score.IsGameOver, Is.False);
            Assert.That(gameOverCount, Is.EqualTo(0));

            score.ApplyFailure();
            Assert.That(score.Reputation, Is.EqualTo(0));
            Assert.That(score.IsGameOver, Is.True);
            Assert.That(gameOverCount, Is.EqualTo(1));

            score.ApplyFailure();
            Assert.That(gameOverCount, Is.EqualTo(1), "после конца партии событие не должно повторяться");
        }

        [Test]
        public void AddCurrency_ПоДостиженииПорога_ОткрываетФинальныйКрафтОдинРаз()
        {
            GameBalanceData balance = _assets.Balance(finalCraftThreshold: 50);
            ScoreManager score = new ScoreManager(balance);

            int unlockCount = 0;
            score.FinalCraftUnlocked += () => unlockCount++;

            score.AddCurrency(30);
            Assert.That(score.IsFinalCraftUnlocked, Is.False);

            score.AddCurrency(25);
            Assert.That(score.Currency, Is.EqualTo(55));
            Assert.That(score.IsFinalCraftUnlocked, Is.True);
            Assert.That(unlockCount, Is.EqualTo(1));

            score.AddCurrency(10);
            Assert.That(unlockCount, Is.EqualTo(1), "разблокировка срабатывает однократно");
        }

        [Test]
        public void AddCurrency_ПослеGameOver_НичегоНеНачисляет()
        {
            ScoreManager score = new ScoreManager(_assets.Balance(reputation: 1));

            score.ApplyFailure();
            score.AddCurrency(100);

            Assert.That(score.Currency, Is.EqualTo(0));
        }

        [Test]
        public void TrySpend_СписываетТолькоЕслиХватает()
        {
            ScoreManager score = new ScoreManager(_assets.Balance(startingCurrency: 10));

            Assert.That(score.TrySpend(4), Is.True);
            Assert.That(score.Currency, Is.EqualTo(6));

            Assert.That(score.TrySpend(7), Is.False);
            Assert.That(score.Currency, Is.EqualTo(6), "неудачная покупка ничего не списывает");
        }

        [Test]
        public void TrySpend_ПослеGameOver_НеПродаёт()
        {
            ScoreManager score = new ScoreManager(_assets.Balance(reputation: 1, startingCurrency: 10));

            score.ApplyFailure();

            Assert.That(score.TrySpend(1), Is.False);
            Assert.That(score.Currency, Is.EqualTo(10));
        }

        [Test]
        public void Refund_ВозвращаетМонеты_НоФинальныйКрафтНеОткрывает()
        {
            ScoreManager score = new ScoreManager(_assets.Balance(finalCraftThreshold: 20, startingCurrency: 20));

            score.TrySpend(15);
            score.Refund(15);

            Assert.That(score.Currency, Is.EqualTo(20));
            Assert.That(score.IsFinalCraftUnlocked, Is.False);
        }

        [Test]
        public void Reset_ВозвращаетСтартовыеЗначения()
        {
            ScoreManager score = new ScoreManager(_assets.Balance(reputation: 1, finalCraftThreshold: 20, startingCurrency: 5));
            score.AddCurrency(30);
            score.ApplyFailure();

            int currencyEvents = 0;
            int reputationEvents = 0;
            score.CurrencyChanged += value => currencyEvents++;
            score.ReputationChanged += value => reputationEvents++;

            score.Reset();

            Assert.That(score.Currency, Is.EqualTo(5));
            Assert.That(score.Reputation, Is.EqualTo(1));
            Assert.That(score.IsGameOver, Is.False);
            Assert.That(score.IsFinalCraftUnlocked, Is.False);
            Assert.That(currencyEvents, Is.EqualTo(1), "UI должен узнать о новых значениях");
            Assert.That(reputationEvents, Is.EqualTo(1));
        }
    }
}
