using System.Collections.Generic;
using NUnit.Framework;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Orders;

namespace RuneWorkbench.Tests
{
    public sealed class OrderManagerTests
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
        public void Begin_ВыдаётПервыйЗаказСПолнымТаймером()
        {
            RuneData rune = _assets.Rune("ansuz");
            RecipeData recipe = _assets.Recipe("amulet", rune, timeLimit: 45f);
            OrderManager orders = NewManager(_assets.Balance(), recipe);

            ActiveOrder started = null;
            orders.OrderStarted += order => started = order;

            orders.Begin();

            Assert.That(orders.Current, Is.Not.Null);
            Assert.That(started, Is.SameAs(orders.Current));
            Assert.That(orders.Current.Recipe, Is.SameAs(recipe));
            Assert.That(orders.Current.TimeRemaining, Is.EqualTo(45f));
        }

        [Test]
        public void Tick_ПоИстеченииВремени_ПровалПоТаймауту()
        {
            RecipeData recipe = _assets.Recipe("amulet", _assets.Rune("ansuz"), timeLimit: 10f);
            OrderManager orders = NewManager(_assets.Balance(pause: 5f), recipe);

            OrderFailReason? reason = null;
            orders.OrderFailed += (failed, failReason) => reason = failReason;

            orders.Begin();
            orders.Tick(9f);
            Assert.That(reason, Is.Null, "заказ не должен падать раньше времени");

            orders.Tick(1.5f);

            Assert.That(reason, Is.EqualTo(OrderFailReason.Timeout));
            Assert.That(orders.Current, Is.Null);
        }

        [Test]
        public void Tick_ПослеПаузы_СтартуетСледующийЗаказ()
        {
            RecipeData recipe = _assets.Recipe("amulet", _assets.Rune("ansuz"));
            OrderManager orders = NewManager(_assets.Balance(pause: 3f), recipe);

            orders.Begin();
            orders.CompleteCurrent();
            Assert.That(orders.Current, Is.Null);

            orders.Tick(2f);
            Assert.That(orders.Current, Is.Null, "пауза между заказами ещё не вышла");

            orders.Tick(1.5f);
            Assert.That(orders.Current, Is.Not.Null);
        }

        [Test]
        public void CurrentTier_РастётТолькоОтВыполненныхЗаказов()
        {
            RuneData rune = _assets.Rune("ansuz");
            RecipeData easy = _assets.Recipe("easy", rune);
            RecipeData hard = _assets.Recipe("hard", rune, tier: 1);
            OrderManager orders = NewManager(_assets.Balance(ordersPerTier: 1), easy, hard);

            orders.Begin();
            Assert.That(orders.Current.Recipe, Is.SameAs(easy), "рецепт первого тира закрыт в начале партии");

            orders.FailCurrent(OrderFailReason.Timeout);
            orders.Tick(0.1f);
            Assert.That(orders.CurrentTier, Is.EqualTo(0), "провал не должен открывать новый тир");
            Assert.That(orders.Current.Recipe, Is.SameAs(easy));

            orders.CompleteCurrent();
            orders.Tick(0.1f);

            Assert.That(orders.CurrentTier, Is.EqualTo(1));
            Assert.That(orders.Current.Recipe, Is.SameAs(hard));
        }

        [Test]
        public void Stop_ПрекращаетВыдачуЗаказов()
        {
            RecipeData recipe = _assets.Recipe("amulet", _assets.Rune("ansuz"));
            OrderManager orders = NewManager(_assets.Balance(), recipe);

            orders.Begin();
            orders.Stop();
            orders.Tick(100f);

            Assert.That(orders.Current, Is.Null);
            Assert.That(orders.IsRunning, Is.False);
        }

        [Test]
        public void Reset_СбрасываетПрогрессиюИОстанавливаетВыдачу()
        {
            RuneData rune = _assets.Rune("ansuz");
            RecipeData easy = _assets.Recipe("easy", rune);
            RecipeData hard = _assets.Recipe("hard", rune, tier: 1);
            OrderManager orders = NewManager(_assets.Balance(ordersPerTier: 1), easy, hard);

            orders.Begin();
            orders.CompleteCurrent();
            Assert.That(orders.CurrentTier, Is.EqualTo(1));

            orders.Reset();
            Assert.That(orders.IsRunning, Is.False);
            Assert.That(orders.Current, Is.Null);
            Assert.That(orders.CompletedOrders, Is.EqualTo(0));

            orders.Begin();
            Assert.That(orders.Current.Recipe, Is.SameAs(easy), "новая партия начинается с первого тира");
        }

        private OrderManager NewManager(GameBalanceData balance, params RecipeData[] recipes)
        {
            return new OrderManager(new List<RecipeData>(recipes), balance, new FirstChoiceRandom());
        }
    }
}
