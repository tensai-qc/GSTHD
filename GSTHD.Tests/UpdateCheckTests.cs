using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using NUnit.Framework;

namespace GSTHD.Tests
{
    /// <summary>The check for a newer release at startup, with GitHub's answer replaced (no network in the tests).</summary>
    [TestFixture]
    public class UpdateCheckTests
    {
        static readonly Version Current = new Version(0, 10, 0, 12345);   // with a build number, as the exe has

        static UpdateCheck.Release Check(Func<Task<string>> answer)
        {
            var previous = UpdateCheck.Fetch;
            try
            {
                UpdateCheck.Fetch = answer;
                return UpdateCheck.NewerReleaseAsync(Current).GetAwaiter().GetResult();
            }
            finally
            {
                UpdateCheck.Fetch = previous;
            }
        }

        static UpdateCheck.Release Check(string json) => Check(() => Task.FromResult(json));

        static string Release(string tag, string page = null) =>
            "{ \"tag_name\": \"" + tag + "\", \"html_url\": \"" + (page ?? "https://github.com/tensai-qc/GSTHD/releases/tag/" + tag) + "\" }";

        [TestCase("v0.11.0", "0.11.0")]
        [TestCase("v0.10.1", "0.10.1")]
        [TestCase("v1.0.0", "1.0.0")]
        [TestCase("0.11.0", "0.11.0")]   // without the v
        [TestCase("v0.11", "0.11.0")]    // two numbers
        public void NewerReleaseShown(string tag, string expected)
        {
            var release = Check(Release(tag));
            if (release == null)
                Assert.Fail($"GitHub's latest release is {tag}, newer than 0.10.0: the update should be shown.");
            var problems = new List<string>();
            if (UpdateCheck.Display(release.Version) != expected)
                problems.Add($"The version shown should be {expected}, it is {UpdateCheck.Display(release.Version)}.");
            if (release.Page != "https://github.com/tensai-qc/GSTHD/releases/tag/" + tag)
                problems.Add($"The page opened should be the release's, it is {release.Page}.");
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [TestCase("v0.10.0")]
        [TestCase("v0.10")]
        [TestCase("v0.9.1")]
        public void SameOrOlderReleaseNotShown(string tag)
        {
            Assert.That(Check(Release(tag)), Is.Null, $"GitHub's latest release is {tag}, not newer than 0.10.0: nothing should be shown.");
        }

        [TestCase(null, "no release")]
        [TestCase("oops", "not JSON")]
        [TestCase("[]", "a list")]
        [TestCase("{ \"tag_name\": \"latest\" }", "a tag that is not a version")]
        [TestCase("{ \"tag_name\": { \"name\": \"v1.0.0\" } }", "a tag that is not text")]
        [TestCase("{ \"message\": \"API rate limit exceeded\" }", "an error message")]
        public void UnexpectedAnswerIgnored(string json, string what)
        {
            UpdateCheck.Release release = null;
            Assert.DoesNotThrow(() => release = Check(json), $"GitHub answering with {what} should not be an error.");
            Assert.That(release, Is.Null, $"GitHub answering with {what}: nothing should be shown.");
        }

        [Test]
        public void UnreachableIgnored()
        {
            UpdateCheck.Release release = null;
            Assert.DoesNotThrow(() => release = Check(() => throw new WebException("No connection")),
                "Without a connection, the check should fail silently.");
            Assert.That(release, Is.Null, "Without a connection, nothing should be shown.");
            Assert.That(Check(() => Task.FromException<string>(new TaskCanceledException())), Is.Null,
                "After a timeout, nothing should be shown.");
        }

        [TestCase("https://example.com/GSTHD.exe")]
        [TestCase("http://github.com/tensai-qc/GSTHD/releases")]
        [TestCase("file:///C:/Windows/System32/calc.exe")]
        public void OnlyGitHubPagesOpened(string page)
        {
            var release = Check(Release("v0.11.0", page));
            Assert.That(release?.Page, Is.EqualTo(UpdateCheck.ReleasesPage),
                $"A release page outside GitHub ({page}) should be replaced by the releases page.");
        }
    }
}
