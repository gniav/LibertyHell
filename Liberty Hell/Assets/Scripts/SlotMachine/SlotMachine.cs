using System;
using LibertyHell.Items;

namespace LibertyHell.SlotMachine
{
    public sealed class SlotMachine
    {
        private readonly SlotRules rules;
        private readonly ISlotRandom random;
        private readonly int[] weights;
        private readonly int totalWeight;

        
        /// <summary>
        /// Создаёт автомат с заданными правилами и источником случайности.
        /// </summary>
        /// <param name="rules"></param>
        /// <param name="random"></param>
        /// <exception cref="ArgumentNullException"></exception>
        /// <exception cref="ArgumentOutOfRangeException"></exception>
        public SlotMachine(SlotRules rules, ISlotRandom random)
        {
            this.rules = rules ?? throw new ArgumentNullException(nameof(rules));
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            weights = rules.CopyWeights();

            long total = 0;
            foreach (int weight in weights)
            {
                if (weight < 0)
                    throw new ArgumentOutOfRangeException(nameof(rules), "Weights cannot be negative.");

                total += weight;
            }

            if (total == 0 || total > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(rules), "The total weight must be positive and fit in an integer.");

            totalWeight = (int)total;
        }

        /// <summary>
        /// Выбирает символы барабанов и возвращает результат вращения.
        /// </summary>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException"></exception>
        public SlotResult Spin() => Generate(weights, totalWeight);

        internal SlotResult Spin(ItemEffects effects)
        {
            if (effects.GuaranteedXXX)
            {
                var guaranteed = new SlotSymbol[rules.ReelCount];
                for (int i = 0; i < guaranteed.Length; i++) guaranteed[i] = SlotSymbol.X;
                return Evaluate(guaranteed);
            }
            if (!effects.HasLure) return Spin();
            var adjusted = new int[weights.Length];
            long total = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                long weight = (long)weights[i] * (i == (int)SlotSymbol.X || i == (int)SlotSymbol.Y ? 3 : 2);
                total += weight;
                if (weight > int.MaxValue || total > int.MaxValue)
                    throw new InvalidOperationException("Lure-adjusted weights exceed the random source range.");
                adjusted[i] = (int)weight;
            }
            return Generate(adjusted, (int)total);
        }

        /// <summary>
        /// Определяет выплату и потерю крови для центральной линии.
        /// </summary>
        /// <param name="first"></param>
        /// <param name="second"></param>
        /// <param name="third"></param>
        /// <returns></returns>
        /// <exception cref="ArgumentOutOfRangeException"></exception>
        public SlotResult Evaluate(SlotSymbol first, SlotSymbol second, SlotSymbol third) =>
            Evaluate(new[] { first, second, third });

        // The central line pays its best matching group, in any positions.
        // Skull damage is independent of money, including a paying pair beside three skulls.
        public SlotResult Evaluate(params SlotSymbol[] symbols)
        {
            if (symbols == null || symbols.Length != rules.ReelCount)
                throw new ArgumentException("The result must match the configured reel count.", nameof(symbols));
            var counts = new int[5];
            foreach (var symbol in symbols) { Validate(symbol); counts[(int)symbol]++; }
            int payout = 0;
            for (int i = 0; i < (int)SlotSymbol.H; i++)
            {
                int count = counts[i];
                int groupPayout = count >= 3 ? checked(rules.TriplePayout((SlotSymbol)i) * (count - 2)) :
                    count == 2 ? rules.PairPayout : 0;
                payout = Math.Max(payout, groupPayout);
            }
            int skulls = counts[(int)SlotSymbol.H];
            int blood = skulls >= 3 ? checked(rules.HTripleBloodLoss * (skulls - 2)) : 0;
            return new SlotResult(symbols, payout, blood);
        }

        private SlotResult Generate(int[] symbolWeights, int total)
        {
            var symbols = new SlotSymbol[rules.ReelCount];
            for (int i = 0; i < symbols.Length; i++) symbols[i] = ChooseSymbol(symbolWeights, total);
            return Evaluate(symbols);
        }

        /// <summary>
        /// Выбирает символ с учётом его веса.
        /// </summary>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException"></exception>
        private SlotSymbol ChooseSymbol() => ChooseSymbol(weights, totalWeight);

        private SlotSymbol ChooseSymbol(int[] weights, int totalWeight)
        {
            int value = random.Next(totalWeight);
            if (value < 0 || value >= totalWeight)
                throw new InvalidOperationException("Random source returned a value outside the requested range.");

            for (int i = 0; i < weights.Length; i++)
            {
                if (value < weights[i])
                    return (SlotSymbol)i;

                value -= weights[i];
            }

            throw new InvalidOperationException("Invalid slot weights.");
        }

        /// <summary>
        /// Проверяет, что символ входит в список допустимых.
        /// </summary>
        /// <param name="symbol"></param>
        /// <exception cref="ArgumentOutOfRangeException"></exception>
        private static void Validate(SlotSymbol symbol)
        {
            if (symbol < SlotSymbol.A || symbol > SlotSymbol.H)
                throw new ArgumentOutOfRangeException(nameof(symbol));
        }
    }
}
