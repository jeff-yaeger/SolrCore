namespace SolrCoreIntegrationTests
{
    using Models;
    using SolrCore;
    using SolrCore.Linq;
    using SolrCore.Query;

    public class LinqDeleteTests
    {
        private const string OddText = @"O'Brien \ ""quoted"" (x) {y} *?";

        [Test]
        public async Task DeleteAsync_WithAWhere_DeletesTheMatchesAndTheirPartsAndNothingElse()
        {
            var tag = Guid.NewGuid().ToString("N");
            var notes = await AddNotesAsync(tag);
            Func<Note, bool> matches = note => note.Text == OddText || note.Text == "Plain";

            await SolrServer.Notes.Where(note => note.Tag == tag && (note.Text == OddText || note.Text == "Plain")).DeleteAsync(SolrCommit.Hard);

            await AssertOnlyTheseAreLeftAsync(notes, notes.Where(note => !matches(note)).ToList());
        }

        [Test]
        public async Task DeleteAsync_WithAnyOnParts_DeletesTheNotesWithThosePartsAndTheirParts()
        {
            var tag = Guid.NewGuid().ToString("N");
            var notes = await AddNotesAsync(tag);
            Func<Note, bool> matches = note => note.Parts != null && note.Parts.Any(part => part.Price > 100);

            await SolrServer.Notes.Where(note => note.Tag == tag).Where(note => note.Parts != null && note.Parts.Any(part => part.Price > 100)).DeleteAsync(SolrCommit.Hard);

            await AssertOnlyTheseAreLeftAsync(notes, notes.Where(note => !matches(note)).ToList());
        }

        [Test]
        public async Task DeleteAsync_WithASearchAndAWhere_DeletesWhatBothMatch()
        {
            var tag = Guid.NewGuid().ToString("N");
            var notes = await AddNotesAsync(tag);

            await SolrServer.Notes.Search(note => note.Tag == tag).Where(note => note.Text != "Plain").DeleteAsync(SolrCommit.Hard);

            await AssertOnlyTheseAreLeftAsync(notes, notes.Where(note => note.Text == "Plain").ToList());
        }

        [Test]
        public async Task DeleteAsync_OnSoftDeletedTypes_MarksTheMatchesInactive()
        {
            var tag = Guid.NewGuid().ToString("N");
            var cheap = new Product { Tag = tag, Name = "Cheap", Price = 5 };
            var dear = new Product { Tag = tag, Name = "Dear", Price = 500 };
            await SolrServer.Products.AddRangeAsync(new[] { cheap, dear }, SolrCommit.Hard);

            await SolrServer.Products.Where(product => product.Tag == tag && product.Price > 100).DeleteAsync(SolrCommit.Hard);

            var visible = await SolrServer.Products.Where(product => product.Tag == tag).ToListAsync();
            var all = await SolrServer.Products.Where(product => product.Tag == tag).IgnoreDefaultQueries().ToListAsync();
            Assert.Multiple(() =>
            {
                Assert.That(visible.Select(product => product.Name), Is.EqualTo(new[] { "Cheap" }));
                Assert.That(all.Single(product => product.Name == "Dear").Active, Is.False);
            });
        }

        [Test]
        public async Task DeleteAsync_WithoutAWhereOrWithTake_ThrowsAndDeletesNothing()
        {
            var tag = Guid.NewGuid().ToString("N");
            var notes = await AddNotesAsync(tag);

            await Assert.ThrowsAsync<InvalidOperationException>(() => SolrServer.Notes.Query().DeleteAsync());
            await Assert.ThrowsAsync<InvalidOperationException>(() => SolrServer.Notes.Where(note => note.Tag == tag).Take(1).DeleteAsync());
            await Assert.ThrowsAsync<InvalidOperationException>(() => SolrServer.Notes.Where(note => note.Tag == tag).Skip(1).DeleteAsync());

            await AssertOnlyTheseAreLeftAsync(notes, notes);
        }

        [Test]
        public async Task DeleteAsync_WithAQueryThatMatchesParents_DeletesTheirPartsToo()
        {
            var tag = Guid.NewGuid().ToString("N");
            var notes = await AddNotesAsync(tag);

            await SolrServer.Notes.DeleteAsync<Note>(new ByField("tag_s", tag), SolrCommit.Hard);

            await AssertOnlyTheseAreLeftAsync(notes, new List<Note>());
        }

        [Test]
        public async Task DeleteAsync_WithAQueryThatMatchesOnlyAPart_DeletesJustThatPart()
        {
            var tag = Guid.NewGuid().ToString("N");
            var notes = await AddNotesAsync(tag);
            var frame = notes.SelectMany(note => note.Parts ?? new List<Part>()).First(part => part.Name == "Frame");

            await SolrServer.Notes.DeleteAsync<Note>(new ByField("id", frame.Id), SolrCommit.Hard);

            var expected = notes.Select(note => new Note { Id = note.Id, Tag = note.Tag, Text = note.Text, Parts = note.Parts?.Where(part => part.Id != frame.Id).ToList() }).ToList();
            await AssertOnlyTheseAreLeftAsync(notes, expected);
        }

        private static async Task<List<Note>> AddNotesAsync(string tag)
        {
            var notes = new List<Note>
            {
                new Note { Tag = tag, Text = OddText, Parts = new List<Part> { new Part { Name = "Bell", Price = 5 } } },
                new Note { Tag = tag, Text = "Plain" },
                new Note { Tag = tag, Text = "Bike", Parts = new List<Part> { new Part { Name = "Frame", Price = 500 }, new Part { Name = "Seat", Price = 50 } } },
                new Note { Tag = tag, Text = "Cheap bike", Parts = new List<Part> { new Part { Name = "Wheel", Price = 20 } } }
            };
            await SolrServer.Notes.AddRangeAsync(notes, SolrCommit.Hard);
            return notes;
        }

        // Looks up every note and part that was added, so a part left behind without its note shows up.
        private static async Task AssertOnlyTheseAreLeftAsync(List<Note> added, List<Note> expected)
        {
            var addedIds = Ids(added);
            var left = await SolrServer.Notes.Where(note => addedIds.Contains(note.Id)).Take(100).ToListAsync();

            Assert.That(left.Select(document => document.Id), Is.EquivalentTo(Ids(expected)));
        }

        private static List<string> Ids(IEnumerable<Note> notes)
        {
            return notes.SelectMany(note => new[] { note.Id }.Concat((note.Parts ?? new List<Part>()).Select(part => part.Id))).ToList();
        }
    }
}
