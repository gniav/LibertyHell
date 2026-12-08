using System;
using LibertyHell.GameLoop;
using LibertyHell.Items;
using LibertyHell.SlotMachine;
using NUnit.Framework;
using UnityEditor;
using Machine = LibertyHell.SlotMachine.SlotMachine;

public class FiveReelSlotTests
{
    [TestCase("Assets/Data/SlotMachine/DefaultSlotSettings.asset", 3)]
    [TestCase("Assets/Data/SlotMachine/FiveReelSlotSettings.asset", 5)]
    public void ConfiguredSkullsOccurAndPayoutsUseRebalancedValues(string path, int reels)
    {
        var settings = AssetDatabase.LoadAssetAtPath<SlotSettings>(path);
        Assert.IsNotNull(settings);
        var machine = new Machine(settings.CreateRules(), new SystemSlotRandom(new Random(12345)));
        int skullCombinations = 0;
        for (int i = 0; i < 100000; i++)
            if (machine.Spin().BloodLoss > 0) skullCombinations++;
        Assert.That(skullCombinations, reels == 5 ? Is.InRange(8500, 9500) : Is.InRange(9500, 10500));

        var symbols = new SlotSymbol[reels];
        for (int i = 0; i < reels; i++) symbols[i] = SlotSymbol.H;
        Assert.Greater(machine.Evaluate(symbols).BloodLoss, 0);
        for (int i = 0; i < 3; i++) symbols[i] = SlotSymbol.A;
        Assert.AreEqual(20, machine.Evaluate(symbols).MoneyPayout);
        symbols[2] = SlotSymbol.H;
        Assert.AreEqual(10, machine.Evaluate(symbols).MoneyPayout);
    }

    private sealed class Sequence : ISlotRandom
    {
        private readonly int[] values;
        private int index;
        public int Calls => index;
        public Sequence(params int[] values) => this.values = values;
        public int Next(int maximum) => values[index++];
    }
    private static SlotRules Rules() => new SlotRules(new[] {40,30,12,12,6}, new[] {30,50,100,150}, 15, 20, 5);
    private static SlotSymbol[] Symbols(string code) => Array.ConvertAll(code.ToCharArray(), c => (SlotSymbol)"ABXYH".IndexOf(c));

    [TestCase("ABXYH", 0, 0)]
    [TestCase("ABXAY", 15, 0)]
    [TestCase("ABABA", 30, 0)]
    [TestCase("AAAAB", 60, 0)]
    [TestCase("AAAAA", 90, 0)]
    [TestCase("BBBBB", 150, 0)]
    [TestCase("XXXXX", 300, 0)]
    [TestCase("YYYYY", 450, 0)]
    [TestCase("HHHAB", 0, 20)]
    [TestCase("HAHHH", 0, 40)]
    [TestCase("HHHHH", 0, 60)]
    [TestCase("HHHAA", 15, 20)]
    [TestCase("AABBY", 15, 0)]
    public void CentralLineUsesAllFivePositions(string code, int payout, int blood)
    {
        var result = new Machine(Rules(), new Sequence()).Evaluate(Symbols(code));
        Assert.AreEqual(5, result.ReelCount);
        Assert.AreEqual(payout, result.MoneyPayout);
        Assert.AreEqual(blood, result.BloodLoss);
        for (int i=0;i<5;i++) Assert.AreEqual(Symbols(code)[i],result[i]);
    }

    [Test]
    public void RandomGenerationDrawsFiveIndependentSymbols()
    {
        var random = new Sequence(0,40,70,82,94);
        var result = new Machine(Rules(), random).Spin();
        Assert.AreEqual(5,random.Calls);
        for(int i=0;i<5;i++) Assert.AreEqual((SlotSymbol)i,result[i]);
    }

    [Test]
    public void ResultOwnsItsSymbolSnapshot()
    {
        var symbols=Symbols("ABXYH");var result=new SlotResult(symbols,0,0);
        symbols[4]=SlotSymbol.A;Assert.AreEqual(SlotSymbol.H,result[4]);
        Assert.Throws<ArgumentException>(()=>new Machine(Rules(),new Sequence()).Evaluate(SlotSymbol.A,SlotSymbol.A,SlotSymbol.A));
    }

    [TestCase(false,60)]
    [TestCase(true,30)]
    public void SkullDamageIsAppliedOnceWithProtection(bool protection,int damage)
    {
        var run=new RunState(new RunParameters(200,100,100,1000,480));
        if(protection)Assert.IsTrue(run.Shop.TryPurchase(ItemId.Protection).Success);
        int before=run.Blood;
        using(var controller=new SlotSpinController(run,new Machine(Rules(),new Sequence(94,94,94,94,94))))
        {
            Assert.IsTrue(controller.TryInteract(out long id));
            Assert.AreEqual(5,controller.PendingResult.Value.ReelCount);
            Assert.IsTrue(controller.TryCompleteSpin(id,out var applied));
            Assert.AreEqual(damage,applied.BloodLost);Assert.AreEqual(before-damage,run.Blood);
            Assert.IsFalse(controller.TryCompleteSpin(id));
        }
    }

    [Test]
    public void GuaranteeCoversFiveReelsAndIsConsumed()
    {
        var run=new RunState(new RunParameters(200,100,100,1000,480));
        Assert.IsTrue(run.Shop.TryPurchase(ItemId.Guarantee).Success);
        using(var controller=new SlotSpinController(run,new Machine(Rules(),new Sequence(0,40,70,82,94))))
        {
            Assert.IsTrue(controller.TryInteract(out long id));var result=controller.PendingResult.Value;
            for(int i=0;i<5;i++)Assert.AreEqual(SlotSymbol.X,result[i]);
            Assert.AreEqual(300,result.MoneyPayout);Assert.IsTrue(controller.TryCompleteSpin(id));
            Assert.AreEqual(490,run.Money);
            Assert.IsTrue(controller.TryInteract(out id));Assert.AreEqual(SlotSymbol.H,controller.PendingResult.Value[4]);
        }
    }

    [Test]
    public void LureStillDrawsFiveReels()
    {
        var run=new RunState(new RunParameters(200,100,100,1000,480));Assert.IsTrue(run.Shop.TryPurchase(ItemId.Lure).Success);
        var random=new Sequence(140,140,140,140,140);
        using(var controller=new SlotSpinController(run,new Machine(Rules(),random)))
        {
            Assert.IsTrue(controller.TryInteract(out long id));Assert.AreEqual(5,random.Calls);
            for(int i=0;i<5;i++)Assert.AreEqual(SlotSymbol.X,controller.PendingResult.Value[i]);
            Assert.IsTrue(controller.TryCompleteSpin(id));
        }
    }
}
