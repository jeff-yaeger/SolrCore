namespace SolrCoreTests
{
    using System;
    using SolrCore;

    public class SolrCommitTests
    {
        [Test]
        public void Within_WhenDelayIsWholeMilliseconds_SendsThem()
        {
            var commit = SolrCommit.Within(TimeSpan.FromSeconds(1));

            Assert.That(commit.ToQueryString(), Is.EqualTo("?commitWithin=1000"));
        }

        [Test]
        public void Within_WhenDelayIsZero_SendsOneMillisecond()
        {
            var commit = SolrCommit.Within(TimeSpan.Zero);

            Assert.That(commit.ToQueryString(), Is.EqualTo("?commitWithin=1"));
        }

        [Test]
        public void Within_WhenDelayIsUnderOneMillisecond_SendsOneMillisecond()
        {
            var commit = SolrCommit.Within(TimeSpan.FromTicks(1));

            Assert.That(commit.ToQueryString(), Is.EqualTo("?commitWithin=1"));
        }

        [Test]
        public void Within_WhenDelayHasPartOfAMillisecond_RoundsUp()
        {
            var commit = SolrCommit.Within(TimeSpan.FromTicks(15_001));

            Assert.That(commit.ToQueryString(), Is.EqualTo("?commitWithin=2"));
        }

        [Test]
        public void Within_WhenDelayIsTheLongestSolrReads_SendsIt()
        {
            var commit = SolrCommit.Within(TimeSpan.FromTicks(int.MaxValue * TimeSpan.TicksPerMillisecond));

            Assert.That(commit.ToQueryString(), Is.EqualTo("?commitWithin=2147483647"));
        }

        [Test]
        public void Within_WhenDelayIsLongerThanSolrReads_Throws()
        {
            var delay = TimeSpan.FromTicks(int.MaxValue * TimeSpan.TicksPerMillisecond + 1);

            Assert.That(() => SolrCommit.Within(delay), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void Within_WhenDelayIsNegative_Throws()
        {
            Assert.That(() => SolrCommit.Within(TimeSpan.FromMilliseconds(-1)), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }
    }
}
