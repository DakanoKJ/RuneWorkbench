using System.Collections.Generic;
using NUnit.Framework;
using RuneWorkbench.Core.Crafting;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Orders;
using RuneWorkbench.Core.Scoring;

namespace RuneWorkbench.Tests
{
    public sealed class CraftingValidatorTests
    {
        private TestAssets _assets;
        private IngredientData _herb;
        private IngredientData _crystal;
        private RuneData _ansuz;
        private RecipeData _amulet;
        private OrderManager _orders;
        private ScoreManager _score;
        private CraftingValidator _validator;

        [SetUp]
        public void SetUp()
        {
            _assets = new TestAssets();
            _herb = _assets.Ingredient("herb");
            _crystal = _assets.Ingredient("crystal");
            _ansuz = _assets.Rune("ansuz");
            _amulet = _assets.Recipe("amulet", _ansuz, reward: 25,
                requirements: new[] { TestAssets.Need(_herb, 2), TestAssets.Need(_crystal, 1) });

            GameBalanceData balance = _assets.Balance(reputation: 3, pause: 5f);
            _score = new ScoreManager(balance);
            _orders = new OrderManager(new List<RecipeData> { _amulet }, balance, new FirstChoiceRandom());
            _validator = new CraftingValidator(_orders, _score);
            _orders.Begin();
        }

        [TearDown]
        public void TearDown()
        {
            _assets.Dispose();
        }

        [Test]
        public void Submit_ВерныеРунаИНабор_НачисляетНаградуИЗакрываетЗаказ()
        {
            CraftOutcome outcome = _validator.Submit(Attempt(_ansuz, _herb, _herb, _crystal));

            Assert.That(outcome, Is.EqualTo(CraftOutcome.Success));
            Assert.That(_score.Currency, Is.EqualTo(25));
            Assert.That(_score.Reputation, Is.EqualTo(3));
            Assert.That(_orders.CompletedOrders, Is.EqualTo(1));
            Assert.That(_orders.Current, Is.Null);
        }

        [Test]
        public void Submit_ПорядокПредметовНеВажен()
        {
            CraftOutcome outcome = _validator.Submit(Attempt(_ansuz, _crystal, _herb, _herb));

            Assert.That(outcome, Is.EqualTo(CraftOutcome.Success));
        }

        [Test]
        public void Submit_НеТаРуна_ПроваливаетЗаказИСнимаетРепутацию()
        {
            RuneData wrongRune = _assets.Rune("laguz");

            OrderFailReason? reason = null;
            _orders.OrderFailed += (recipe, failReason) => reason = failReason;

            CraftOutcome outcome = _validator.Submit(Attempt(wrongRune, _herb, _herb, _crystal));

            Assert.That(outcome, Is.EqualTo(CraftOutcome.WrongRune));
            Assert.That(reason, Is.EqualTo(OrderFailReason.FailedCraft));
            Assert.That(_score.Reputation, Is.EqualTo(2));
            Assert.That(_score.Currency, Is.EqualTo(0));
        }

        [Test]
        public void Submit_НеХватаетПредмета_ПровалПоИнгредиентам()
        {
            CraftOutcome outcome = _validator.Submit(Attempt(_ansuz, _herb, _crystal));

            Assert.That(outcome, Is.EqualTo(CraftOutcome.WrongIngredients));
            Assert.That(_score.Reputation, Is.EqualTo(2));
        }

        [Test]
        public void Submit_ЛишнийПредмет_ТожеПровал()
        {
            IngredientData extra = _assets.Ingredient("feather");

            CraftOutcome outcome = _validator.Submit(Attempt(_ansuz, _herb, _herb, _crystal, extra));

            Assert.That(outcome, Is.EqualTo(CraftOutcome.WrongIngredients));
        }

        [Test]
        public void Submit_БезАктивногоЗаказа_НичегоНеМеняет()
        {
            _orders.Stop();

            CraftOutcome outcome = _validator.Submit(Attempt(_ansuz, _herb, _herb, _crystal));

            Assert.That(outcome, Is.EqualTo(CraftOutcome.NoActiveOrder));
            Assert.That(_score.Reputation, Is.EqualTo(3));
            Assert.That(_score.Currency, Is.EqualTo(0));
        }

        private static CraftAttempt Attempt(RuneData rune, params IngredientData[] placed)
        {
            return new CraftAttempt(rune, new List<IngredientData>(placed));
        }
    }
}
