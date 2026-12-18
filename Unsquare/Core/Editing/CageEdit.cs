using System;
using Unsquare.Core.Cage;

namespace Unsquare.Core.Editing
{
    /// <summary>
    /// One undoable cage edit: a building's target deformation before and after the change, and the cage offsets the
    /// user saw then (null if unknown). A raised edit cage can show a step the lot-box spec rounds away.
    /// </summary>
    public readonly struct CageEdit<TKey>
    {
        public CageEdit(TKey building, DeformSpec before, DeformSpec after, CageOffsets beforeView = null,
            CageOffsets afterView = null)
        {
            Building = building;
            Before = before ?? throw new ArgumentNullException(nameof(before));
            After = after ?? throw new ArgumentNullException(nameof(after));
            BeforeView = beforeView;
            AfterView = afterView;
        }

        public TKey Building { get; }
        public DeformSpec Before { get; }
        public DeformSpec After { get; }
        public CageOffsets BeforeView { get; }
        public CageOffsets AfterView { get; }
    }
}
