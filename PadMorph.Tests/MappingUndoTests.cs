using System;
using System.Collections.Generic;
using System.Linq;
using PadMorph.Engine.Data;
using PadMorph.Services;
using Xunit;

namespace PadMorph.Tests
{
    /// <summary>Undo for mapping edits.</summary>
    public sealed class MappingUndoTests
    {
        private MappingSet _set = new();
        private readonly MappingUndo _undo;

        public MappingUndoTests() => _undo = new MappingUndo(slot => slot == 0 ? _set : null);

        private void Map(string target, string input, string layer = "Base")
        {
            _undo.Begin(0, layer);
            var row = _set.Rows.FirstOrDefault(r => r.Target == target && r.LayerMask == layer);
            if (row == null) _set.Rows.Add(row = new MappingRow { Target = target, LayerMask = layer });
            row.Sources = input == null ? new() : new() { new MappingSource { Descriptor = input } };
        }

        private string Input(string target, string layer = "Base")
            => _set.Rows.FirstOrDefault(r => r.Target == target && r.LayerMask == layer)?.Sources.FirstOrDefault()?.Descriptor;

        [Fact]
        public void EachEditIsAStep_AndUndoWalksBack()
        {
            Map("ButtonA", "Button 0");
            Assert.True(_undo.Commit(0));
            Map("ButtonA", "Button 1");
            Assert.True(_undo.Commit(0));
            Assert.True(_undo.Undo(0, "Base"));
            Assert.Equal("Button 0", Input("ButtonA"));
            Assert.True(_undo.Undo(0, "Base"));
            Assert.Null(Input("ButtonA"));
            Assert.False(_undo.CanUndo(0, "Base"));
            Assert.False(_undo.Undo(0, "Base"));
        }

        [Fact]
        public void ClearAll_IsOneStep()
        {
            Map("ButtonA", "Button 0");
            Map("ButtonB", "Button 1");
            _undo.Commit(0);
            Map("ButtonA", null);
            Map("ButtonB", null);
            _undo.Commit(0);
            _undo.Undo(0, "Base");
            Assert.Equal(("Button 0", "Button 1"), (Input("ButtonA"), Input("ButtonB")));
        }

        [Fact]
        public void AnEditThatChangedNothing_IsNoStep()
        {
            Map("ButtonA", "Button 0");
            _undo.Commit(0);
            Map("ButtonA", "Button 0");
            Map("ButtonB", null);
            Assert.False(_undo.Commit(0));
        }

        [Fact]
        public void ALayerUndoesItsOwnEdits_AndLeavesTheOthers()
        {
            Map("ButtonA", "Button 0");
            _undo.Commit(0);
            Map("ButtonA", "Button 5", "Shift");
            _undo.Commit(0);
            Assert.True(_undo.Undo(0, null));
            Assert.Null(Input("ButtonA"));
            Assert.Equal("Button 5", Input("ButtonA", "Shift"));
        }

        [Fact]
        public void AnotherProfilesRows_CannotBeUndoneInto()
        {
            Map("ButtonA", "Button 0");
            _undo.Commit(0);
            Map("ButtonA", "Button 1");
            _set = new MappingSet();
            Assert.False(_undo.Commit(0));
            Assert.False(_undo.CanUndo(0, "Base"));
            Assert.Empty(_set.Rows);
        }

        [Fact]
        public void TheOldRowsGoInAsANewList_AndTheStepsAreBounded()
        {
            for (int i = 0; i <= MappingUndo.Depth + 5; i++)
            {
                Map("ButtonA", "Button " + i);
                _undo.Commit(0);
            }
            var before = _set.Rows;
            int steps = 0;
            while (_undo.Undo(0, "Base")) steps++;
            Assert.NotSame(before, _set.Rows);
            Assert.Equal(MappingUndo.Depth, steps);
            Assert.False(_undo.CanUndo(7, "Base"));
        }

        /// <summary>An assistant's rows are read back at once, and that read
        /// loads the page from the store: a change not in the store yet was
        /// lost, and reported as written.</summary>
        [Fact]
        public void AnAssistantsRows_ReachTheStoreBeforeTheyAreReadBack()
        {
            string code = ExtrasPageTests.RepoText("PadMorph.App", "MainWindow.Assistant.cs");
            foreach (string method in new[] { "public void SetMappings(", "public void ClearMappings(" })
            {
                string body = code.Substring(code.IndexOf(method, StringComparison.Ordinal));
                body = body.Substring(0, body.IndexOf("MarkDirty();", StringComparison.Ordinal));
                Assert.Contains("PushUiExtraSourcesIntoSlotMappingSets();", body);
            }
        }

    }
}
