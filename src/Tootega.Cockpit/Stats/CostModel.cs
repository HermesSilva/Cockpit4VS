using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Tootega.Cockpit.Protocol;

namespace Tootega.Cockpit.Stats
{
    /// <summary>Prices per 1M tokens, in USD. An estimate, and labelled as one in the UI.</summary>
    internal sealed class TokenPrice
    {
        public double Input { get; set; }
        public double Output { get; set; }
        /// <summary>Roughly 1.25x input.</summary>
        public double CacheWrite { get; set; }
        /// <summary>Roughly 0.1x input.</summary>
        public double CacheRead { get; set; }
        /// <summary>Prompt size (input + cache write + cache read) past which <see cref="LongPrompt"/> applies.</summary>
        public long LongPromptAbove { get; set; }
        /// <summary>A second tier for the whole request once its prompt passes <see cref="LongPromptAbove"/>.</summary>
        public TokenPrice LongPrompt { get; set; }
    }

    /// <summary>
    /// Cost estimation and context-window derivation. Extracted from
    /// src/stats/StatsAggregator.ts, where the price table and the limit rules lived inline.
    ///
    /// Both are estimates built from what can be known locally, and both are deliberate about
    /// it: the cost is a table lookup shown as "estimated", never presented as an invoice, and
    /// the context limit prefers a real value discovered from /v1/models over any pattern
    /// match on the model id.
    /// </summary>
    internal static class CostModel
    {
        /// <summary>
        /// Prompt cache life — Claude Code's extended 1h TTL. After this much idle time the
        /// cached prefix expires and the next turn rewrites everything, a cold reset. Every
        /// request that hits the prefix RESTARTS this window, which is what makes a keep-alive
        /// possible.
        /// </summary>
        public const long CacheLifeMs = 60 * 60 * 1000L;

        // First match wins, so a versioned row must sit above its family's catch-all. The 5.x
        // rows broke the family pricing: the 5.5 pair is cheaper per token (CLI 2.1.280/2.1.284),
        // and the cache reads of Sonnet 5.5 ($0.10, 2.1.296), Opus 5.5 ($0.20) and Fable 5.1
        // ($0.25) are flat rather than 0.1x input. Haiku 5.5 (2.1.293) is the first row with a
        // long-prompt tier. Fable/Mythos 5.2 (2.1.321) is cheaper than 5.1: $8/$40, cache
        // read $0.20.
        private static readonly List<KeyValuePair<Regex, TokenPrice>> Prices =
            new List<KeyValuePair<Regex, TokenPrice>>
            {
                // The other agents report no price and this table is Claude's: a GPT or Gemini id,
                // or an agent that names no model at all, must not fall into DefaultPrice.
            Price("^(?:gpt|codex|gemini|copilot|antigravity)", 0, 0, 0, 0),
            Price("opus-5-5", 4, 20, 5, 0.2),
                Price("sonnet-5-5", 2, 10, 2.5, 0.1),
                LongPromptTier(Price("haiku-5-5", 0.1, 0.5, 0.125, 0.01), 100_000, 0.5, 2.5, 0.625, 0.05),
                Price("(?:fable|mythos)-5-2", 8, 40, 10, 0.2),
                Price("(?:fable|mythos)-5-1", 10, 50, 12.5, 0.25),
                Price("opus", 5, 25, 6.25, 0.5),
                Price("sonnet", 3, 15, 3.75, 0.3),
                Price("haiku", 1, 5, 1.25, 0.1),
                Price("fable|mythos", 10, 50, 12.5, 1),
            };

        private static readonly TokenPrice DefaultPrice =
            new TokenPrice { Input = 5, Output = 25, CacheWrite = 6.25, CacheRead = 0.5 };

        // Fast mode rates, applied when the request's usage says `speed: "fast"` — the same
        // rule the CLI prices by (tables read from the 2.1.321 binary). Not a flat 2x: the
        // cache read is $0.40 on both 5.x rows. A model without a row here falls back to its
        // standard price, as in the CLI.
        private static readonly List<KeyValuePair<Regex, TokenPrice>> FastPrices =
            new List<KeyValuePair<Regex, TokenPrice>>
            {
                Price("(?:fable|mythos)-5-2", 16, 80, 20, 0.4),
                Price("opus-5-5", 8, 40, 10, 0.4),
                Price(@"opus-(?:5|4-8)\b", 10, 50, 12.5, 1),
                Price(@"opus-4-[67]\b", 30, 150, 37.5, 3),
            };

        private static KeyValuePair<Regex, TokenPrice> Price(string pattern, double input, double output,
                                                             double cacheWrite, double cacheRead)
        {
            return new KeyValuePair<Regex, TokenPrice>(
                new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled),
                new TokenPrice { Input = input, Output = output, CacheWrite = cacheWrite, CacheRead = cacheRead });
        }

        private static KeyValuePair<Regex, TokenPrice> LongPromptTier(KeyValuePair<Regex, TokenPrice> row, long above,
                                                                      double input, double output,
                                                                      double cacheWrite, double cacheRead)
        {
            row.Value.LongPromptAbove = above;
            row.Value.LongPrompt =
                new TokenPrice { Input = input, Output = output, CacheWrite = cacheWrite, CacheRead = cacheRead };
            return row;
        }

        /// <summary>
        /// The model's price, at the tier a request of <paramref name="promptTokens"/> (input +
        /// cache write + cache read) is billed at. The CLI applies a long-prompt tier to the
        /// WHOLE request, output included, once the prompt passes the threshold — so the caller
        /// passes the request's own prompt size, never a session total. <paramref name="speed"/>
        /// is the request's <c>usage.speed</c>.
        /// </summary>
        public static TokenPrice PriceFor(string model, long promptTokens = 0, string speed = null)
        {
            if (string.IsNullOrEmpty(model)) return DefaultPrice;
            if (speed == "fast")
            {
                foreach (var entry in FastPrices)
                {
                    if (entry.Key.IsMatch(model)) return entry.Value;
                }
            }
            foreach (var entry in Prices)
            {
                if (!entry.Key.IsMatch(model)) continue;
                var price = entry.Value;
                return price.LongPrompt != null && promptTokens > price.LongPromptAbove ? price.LongPrompt : price;
            }
            // An unrecognised model is priced as the most expensive family rather than as
            // free: under-reporting cost is the worse error for a transparency panel.
            return DefaultPrice;
        }

        /// <summary>Estimated cost of a usage block, from the model's price table.</summary>
        public static double EstimateCost(Usage usage, string model)
        {
            if (usage == null) return 0;
            var input = Num(usage.InputTokens);
            var create = Num(usage.CacheCreationInputTokens);
            var read = Num(usage.CacheReadInputTokens);
            var price = PriceFor(model, input + create + read, usage.Speed);
            return (input * price.Input
                    + create * price.CacheWrite
                    + read * price.CacheRead
                    + Num(usage.OutputTokens) * price.Output) / 1_000_000.0;
        }

        /// <summary>
        /// Defensive coercion for a token count off the stream: a finite value above zero, or
        /// zero. A malformed usage block must not make the panel show negative or NaN.
        /// </summary>
        public static long Num(long? value)
        {
            return value.HasValue && value.Value > 0 ? value.Value : 0;
        }

        // --- Context window ---

        private static readonly Regex OneMSuffix = new Regex(@"\[1m\]", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RepeatedOneM = new Regex(@"(\[1m\])(\[1m\])+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex Claude5Family = new Regex(@"(?:fable|sonnet|opus|haiku|mythos|spark)-5\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex MuseSpark = new Regex(@"muse-spark", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly object Gate = new object();

        /// <summary>
        /// Real context windows per model, populated by discovery from /v1/models. This is the
        /// source of truth for models that are natively 1M but carry no [1m] suffix, which no
        /// pattern match can reliably guess.
        /// </summary>
        private static readonly Dictionary<string, long> KnownContextLimits =
            new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Whether the engine we spawn has the 1M window disabled
        /// (CLAUDE_CODE_DISABLE_1M_CONTEXT). Injected by the host, because this type does no
        /// I/O. Since CLI 2.1.223 it caps EVERY 1M model at 200K.
        /// </summary>
        private static bool _oneMDisabled;

        public static void SetOneMContextDisabled(bool disabled)
        {
            lock (Gate) _oneMDisabled = disabled;
        }

        /// <summary>Records a model's real context window. Invalid values are ignored.</summary>
        public static void RegisterModelContext(string model, long? tokens)
        {
            if (string.IsNullOrEmpty(model) || !tokens.HasValue || tokens.Value <= 0) return;
            lock (Gate) KnownContextLimits[ContextKey(model)] = tokens.Value;
        }

        /// <summary>Test seam: forgets everything discovery recorded.</summary>
        internal static void ResetDiscoveredContexts()
        {
            lock (Gate)
            {
                KnownContextLimits.Clear();
                _oneMDisabled = false;
            }
        }

        /// <summary>Lookup key: the id without its [1m] suffix.</summary>
        private static string ContextKey(string model) => OneMSuffix.Replace(model, string.Empty);

        /// <summary>
        /// Claude Code's effective limit:
        ///  - a [1m] suffix means 1M;
        ///  - a real context discovered from /v1/models wins over any guess;
        ///  - the Claude 5 family is natively 1M even without the suffix (the fallback used
        ///    before discovery has answered);
        ///  - otherwise 200K.
        ///
        /// With the 1M window disabled everything is capped at 200K, because that is where the
        /// CLI auto-compacts whatever the model's own window says.
        /// </summary>
        public static long DeriveContextLimit(string model)
        {
            if (string.IsNullOrEmpty(model)) return 200_000;

            bool disabled;
            long discovered;
            lock (Gate)
            {
                disabled = _oneMDisabled;
                KnownContextLimits.TryGetValue(ContextKey(model), out discovered);
            }

            long Cap(long value) => disabled ? Math.Min(value, 200_000) : value;

            if (OneMSuffix.IsMatch(model)) return Cap(1_000_000);
            if (discovered > 0) return Cap(discovered);
            if (Claude5Family.IsMatch(model)) return Cap(1_000_000);
            // Not capped: this one is 1M by construction, not by the [1m] opt-in.
            if (MuseSpark.IsMatch(model)) return 1_000_000;
            return 200_000;
        }

        /// <summary>
        /// Collapses repeated [1m] suffixes.
        ///
        /// The CLI normalizes this itself now, but a resumed old session can still carry the
        /// duplicated id — and left alone it would both display wrong and confuse the price
        /// lookup.
        /// </summary>
        public static string NormalizeModel(string model)
        {
            return string.IsNullOrEmpty(model) ? model : RepeatedOneM.Replace(model, "$1");
        }
    }
}
