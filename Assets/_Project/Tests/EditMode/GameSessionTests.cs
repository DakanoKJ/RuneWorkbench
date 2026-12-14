using System.Collections.Generic;
using NUnit.Framework;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Orders;
using UnityEngine;

namespace RuneWorkbench.Tests
{
    public sealed class GameSessionTests
    {
        private TestAssets _assets;
        private GameObject _sessionHost;
        private GameSession _session;

        [SetUp]
        public void SetUp()
        {
            _assets = new TestAssets();
            _sessionHost = new GameObject("Test_GameSession");
            _session = _sessionHost.AddComponent<GameSession>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_sessionHost != null)
            {
                Object.DestroyImmediate(_sessionHost);
            }

            _assets.Dispose();
        }

        [Test]
        public void Tick_ТаймаутЗаказа_СнимаетРепутацию()
        {
            RecipeData recipe = _assets.Recipe("timed_recipe", _assets.Rune("rune"), timeLimit: 5f);
            GameBalanceData balance = _assets.Balance(reputation: 3);

            _session.Configure(balance, new[] { recipe }, new RuneData[0]);
            _session.Begin();

            Assert.That(_session.Score.Reputation, Is.EqualTo(3));
            Assert.That(_session.Orders.Current, Is.Not.Null);

            // Симулируем истечение времени заказа
            _session.Orders.Tick(6f);

            Assert.That(_session.Score.Reputation, Is.EqualTo(2), "Таймаут должен списывать репутацию");
        }

        [Test]
        public void Tick_ТаймаутПриНулевойРепутации_ВызываетGameOverИОстанавливаетЗаказы()
        {
            RecipeData recipe = _assets.Recipe("timed_recipe", _assets.Rune("rune"), timeLimit: 5f);
            GameBalanceData balance = _assets.Balance(reputation: 1);

            _session.Configure(balance, new[] { recipe }, new RuneData[0]);
            _session.Begin();

            // Симулируем истечение времени заказа при последней единице репутации
            _session.Orders.Tick(6f);

            Assert.That(_session.Score.Reputation, Is.EqualTo(0));
            Assert.That(_session.Score.IsGameOver, Is.True);
            Assert.That(_session.Orders.IsRunning, Is.False, "После Game Over выдача заказов должна прекратиться");
        }

        [Test]
        public void Restart_СбрасываетВалютуРепутациюПрогрессиюИНачинаетНовыйЗаказ()
        {
            RuneData rune = _assets.Rune("rune");
            RecipeData recipe = _assets.Recipe("recipe", rune, timeLimit: 10f, reward: 25);
            GameBalanceData balance = _assets.Balance(reputation: 2, startingCurrency: 30);

            _session.Configure(balance, new[] { recipe }, new[] { rune });
            _session.Begin();

            _session.SubmitCraft(rune, new IngredientData[0]);
            Assert.That(_session.Orders.CompletedOrders, Is.EqualTo(1));
            Assert.That(_session.Score.Currency, Is.EqualTo(55));

            _session.Score.ApplyFailure();
            Assert.That(_session.Score.Reputation, Is.EqualTo(1));

            bool restartedFired = false;
            _session.Restarted += () => restartedFired = true;

            _session.Restart();

            Assert.That(restartedFired, Is.True, "Событие Restarted должно срабатывать");
            Assert.That(_session.Score.Currency, Is.EqualTo(30));
            Assert.That(_session.Score.Reputation, Is.EqualTo(2));
            Assert.That(_session.Score.IsGameOver, Is.False);
            Assert.That(_session.Orders.CompletedOrders, Is.EqualTo(0));
            Assert.That(_session.Orders.IsRunning, Is.True);
            Assert.That(_session.Orders.Current, Is.Not.Null, "После рестарта сразу должен выдать первый заказ");
        }
    }
}
