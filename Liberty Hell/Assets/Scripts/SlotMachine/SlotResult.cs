namespace LibertyHell.SlotMachine
{
    public readonly struct SlotResult
    {
        private readonly SlotSymbol[] symbols;
        public int ReelCount => symbols == null ? 0 : symbols.Length;
        public SlotSymbol this[int index] => symbols[index];
        public SlotSymbol First => this[0];
        public SlotSymbol Second => this[1];
        public SlotSymbol Third => this[2];
        public int MoneyPayout { get; }
        public int BloodLoss { get; }

        /// <summary>
        /// Создаёт результат вращения с символами, выплатой и потерей крови.
        /// </summary>
        /// <param name="first"></param>
        /// <param name="second"></param>
        /// <param name="third"></param>
        /// <param name="moneyPayout"></param>
        /// <param name="bloodLoss"></param>
        public SlotResult(SlotSymbol first, SlotSymbol second, SlotSymbol third, int moneyPayout, int bloodLoss)
            : this(new[] { first, second, third }, moneyPayout, bloodLoss) { }

        public SlotResult(SlotSymbol[] symbols, int moneyPayout, int bloodLoss)
        {
            if (symbols == null || (symbols.Length != 3 && symbols.Length != 5))
                throw new System.ArgumentException("A result must contain three or five reels.", nameof(symbols));
            foreach (var symbol in symbols)
                if (symbol < SlotSymbol.A || symbol > SlotSymbol.H)
                    throw new System.ArgumentOutOfRangeException(nameof(symbols));
            this.symbols = (SlotSymbol[])symbols.Clone();
            MoneyPayout = moneyPayout;
            BloodLoss = bloodLoss;
        }

    }

    // Result reported after the spin has been applied to the run.
    public readonly struct AppliedSpinResult
    {
        public SlotResult Result { get; }
        public int BloodLost { get; }

        public AppliedSpinResult(SlotResult result, int bloodLost)
        {
            Result = result;
            BloodLost = bloodLost;
        }
    }
}
