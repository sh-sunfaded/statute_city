using System.Linq;
using StatuteCity.Core;
using Xunit;
using static StatuteCity.Core.Tests.TestSupport;

namespace StatuteCity.Core.Tests
{
    public class EndingTests
    {
        private static EndingTable Table(string json)
        {
            var b = CoreData.ParseBalance(ReadData("balance.json")).Value;
            var t = CoreData.ParseEndings(json, b);
            Assert.True(t.IsOk, t.IsOk ? "" : t.Error.ToString());
            return t.Value;
        }

        private static int[] W(int axis, int value)
        {
            var w = new int[16];
            w[axis] = value;
            return w;
        }

        [Fact]
        public void EqualDistanceGoesToSmallerId()
        {
            // Points at +100 and -100 on axis 0, listed with the larger id first.
            var t = Table("{\"references\":[" +
                "{\"id\":9,\"name\":\"p\",\"point\":[100,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0]}," +
                "{\"id\":4,\"name\":\"m\",\"point\":[-100,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0]}],\"hidden\":[]}");
            Assert.Equal(4, EndingJudge.Nearest(new int[16], t));
            Assert.Equal(9, EndingJudge.Nearest(W(0, 1), t));
        }

        [Fact]
        public void NearestUsesSquaredEuclideanDistance()
        {
            var t = DefaultEngine().Data.Endings;
            Assert.Equal(5, EndingJudge.Nearest(W(5, 900), t));    // 警察都市
            Assert.Equal(12, EndingJudge.Nearest(W(12, 100), t));  // near the origin: balanced
            Assert.Equal(25, EndingJudge.SquaredDistance(W(0, 3), W(1, 4)));
        }

        [Fact]
        public void HiddenEndingTakesPriorityInIdOrder()
        {
            var t = Table("{\"references\":[{\"id\":1,\"name\":\"o\",\"point\":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0]}]," +
                "\"hidden\":[" +
                "{\"id\":30,\"name\":\"b\",\"all\":[{\"metric\":\"w\",\"axis\":0,\"op\":\">=\",\"value\":100}]}," +
                "{\"id\":20,\"name\":\"a\",\"all\":[{\"metric\":\"w\",\"axis\":0,\"op\":\">=\",\"value\":100},{\"metric\":\"turn\",\"op\":\"<=\",\"value\":3}]}]}");
            var s = DefaultEngine().Reset(1);
            s.W[0] = 200;
            Assert.Equal(20, EndingJudge.Judge(s, t));
            s.Turn = 4;
            Assert.Equal(30, EndingJudge.Judge(s, t));
            s.W[0] = 99;
            Assert.Equal(1, EndingJudge.Judge(s, t));
        }

        // Reachability of the four default hidden endings through real statute sequences (spec 9, duet L2).

        [Fact]
        public void HiddenLawParadiseIsReachable()
        {
            var e = DefaultEngine();
            var s = e.Reset(11);
            Submit(e, s, Fillers(1, 12));
            for (int t = 2; t <= 20; t++) Submit(e, s, "[期限:2]" + Filler(100 + t));
            Assert.True(s.RunEnded);
            Assert.Equal(101, s.EndingId);
        }

        [Fact]
        public void HiddenFiscalCollapseIsReachable()
        {
            var e = DefaultEngine();
            var s = e.Reset(12);
            Submit(e, s, "減税する", "年金を増額する");
            Submit(e, s, "減税する", "年金を増額する");
            Submit(e, s, "財政出動を行う", "介護を拡充する");
            Assert.False(s.RunEnded);
            Submit(e, s, "減税する", "年金を増額する");
            Assert.True(s.RunEnded);
            Assert.Equal(102, s.EndingId);
        }

        [Fact]
        public void HiddenLoopholeCityIsReachable()
        {
            var e = DefaultEngine();
            var s = e.Reset(13);
            Submit(e, s, new[] { "[曖昧:0.8]" + Filler(0) }.Concat(Fillers(1, 23)).ToArray());
            Assert.Equal(3, s.LoopholeCount);
            Submit(e, s, "監視カメラを設置する");
            Submit(e, s, "監視カメラを設置する");
            Submit(e, s, "監視カメラを設置する");
            Submit(e, s, "監視カメラを設置する");
            Assert.True(s.RunEnded);
            Assert.Equal(103, s.EndingId);
        }

        [Fact]
        public void HiddenTechnopolisIsReachable()
        {
            var e = DefaultEngine();
            var s = e.Reset(14);
            for (int i = 0; i < 4; i++) Submit(e, s, "研究開発を支援する", "再エネを推進する", "企業誘致を進める");
            Assert.True(s.RunEnded);
            Assert.Equal(104, s.EndingId);
        }

        [Fact]
        public void EveryReferenceEndingIsReachableByConcentratedPlay()
        {
            // For each reference point, push its non-zero axes with matching-sign keywords until the run ends,
            // and check the nearest-reference judgement. This guards against provisional coordinates that can never win.
            var e = DefaultEngine();
            var kws = e.Data.Keywords;
            foreach (var r in e.Data.Endings.References)
            {
                if (r.Point.All(x => x == 0)) continue;
                var s = e.Reset(r.Id);
                var axes = Enumerable.Range(0, 16).Where(a => r.Point[a] != 0).OrderByDescending(a => System.Math.Abs(r.Point[a])).ThenBy(a => a).ToArray();
                for (int turn = 0; turn < 20 && !s.RunEnded; turn++)
                {
                    var texts = axes
                        .Where(a => System.Math.Abs(s.W[a]) < System.Math.Abs(r.Point[a]) || a == axes[0])
                        .Select(a => kws.Where(k => k.Axis == a && System.Math.Sign(k.Delta) == System.Math.Sign(r.Point[a]))
                                        .OrderByDescending(k => System.Math.Abs(k.Delta)).ThenBy(k => k.Keyword, System.StringComparer.Ordinal).First().Keyword)
                        .ToArray();
                    Submit(e, s, texts);
                }
                Assert.True(s.RunEnded);
                Assert.Equal(r.Id, EndingJudge.Nearest(s.W, e.Data.Endings));
            }
        }
    }
}
