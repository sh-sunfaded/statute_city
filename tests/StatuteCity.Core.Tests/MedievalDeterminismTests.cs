using System.Collections.Generic;
using StatuteCity.Core;
using Xunit;

namespace StatuteCity.Core.Tests
{
    public class MedievalDeterminismTests
    {
        private static string Hash(MedievalState s)
        {
            return StateSerializer.Sha256Hex(MedievalStateSerializer.ToCanonicalJson(s));
        }

        private static List<string> RunHashes(MedievalCoreData data, string[] texts)
        {
            MedievalEngine engine = new MedievalEngine(data);
            var reset = engine.Reset(4242);
            Assert.True(reset.IsOk);
            MedievalState state = reset.Value;
            var hashes = new List<string> { Hash(state) };
            for (int i = 0; i < texts.Length; i++)
            {
                var r = engine.SubmitTurn(state, new[] { texts[i] });
                Assert.True(r.IsOk, r.IsOk ? "" : r.Error.ToString());
                hashes.Add(Hash(state));
            }
            return hashes;
        }

        [Fact]
        public void SameSeedAndStatutes_ProduceSameHashes()
        {
            MedievalCoreData data = TestSupport.LoadMedievalData();
            string[] texts = TestSupport.MedievalScenarioTexts();
            List<string> first = RunHashes(data, texts);
            List<string> second = RunHashes(data, texts);
            Assert.Equal(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++) Assert.Equal(first[i], second[i]);
        }

        [Fact]
        public void ChangingOneStatute_ChangesResult()
        {
            MedievalCoreData data = TestSupport.LoadMedievalData();
            string[] texts = TestSupport.MedievalScenarioTexts();
            List<string> baseline = RunHashes(data, texts);
            string baselineFinal = baseline[baseline.Count - 1];

            string[] changedFirst = (string[])texts.Clone();
            changedFirst[0] = "十分金を導入する";
            List<string> firstRun = RunHashes(data, changedFirst);
            Assert.NotEqual(baseline[1], firstRun[1]);
            Assert.NotEqual(baselineFinal, firstRun[firstRun.Count - 1]);

            string[] changedLater = (string[])texts.Clone();
            changedLater[9] = "耐火建築を広める";
            List<string> laterRun = RunHashes(data, changedLater);
            Assert.Equal(baseline[9], laterRun[9]);
            Assert.NotEqual(baseline[10], laterRun[10]);
            Assert.NotEqual(baselineFinal, laterRun[laterRun.Count - 1]);
        }
    }
}
