using System;
using System.Collections.Generic;
using PadMorph.Services;
using PadMorph.Services.Automation.Web;
using Xunit;

namespace PadMorph.Tests
{
    public partial class ClientRunChildTests
    {
        // ─────────────────────────────────────────────
        //  The fences a test's child carries
        // ─────────────────────────────────────────────

        /// <summary>The variables of a test's child: the test's own pipe
        /// under the name PadMorph's web helper reads it by
        /// (WebHelper.PipeVariable), which makes the child's run a test's
        /// (ClientRun.Seams.ForThisRun).</summary>
        internal static Func<string, string> ChildVariables(string pipe)
            => name => name == WebHelper.PipeVariable ? pipe : null;

    }
}
