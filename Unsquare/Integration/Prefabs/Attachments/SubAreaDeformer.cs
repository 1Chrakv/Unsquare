using Game.Prefabs;
using Unity.Mathematics;
using Unsquare.Core.Deformation;

namespace Unsquare.Integration.Prefabs.Attachments
{
    /// <summary>
    /// Deforms lot areas (grass, paving, …) in the variant's prefab data. Nodes on a mesh follow the building unless
    /// they lie at the lot ground. Existing area entities are updated after the swap; the game creates them once.
    /// </summary>
    internal sealed class SubAreaDeformer : IAttachmentDeformer
    {
        public AttachmentKind Kind => AttachmentKind.Areas;

        public AttachmentCount Apply(ObjectGeometryPrefab clone, ObjectGeometryPrefab source, AttachmentContext context)
        {
            var subAreas = PrefabCloning.GetOwnedComponent<ObjectSubAreas>(clone, source);
            if (subAreas == null || subAreas.m_SubAreas == null)
                return new AttachmentCount("areas", 0, 0);

            int deformedCount = 0, lotNodes = 0;
            var result = new ObjectSubAreaInfo[subAreas.m_SubAreas.Length];
            for (int i = 0; i < result.Length; i++)
            {
                var original = subAreas.m_SubAreas[i];
                result[i] = original;
                if (original?.m_NodePositions == null)
                    continue;
                lotNodes += CountLotNodes(original, context);
                if (TryDeform(original, context, context.Ground, out var deformed, out int contactsBefore,
                        out int contactsAfter))
                {
                    result[i] = deformed;
                    deformedCount++;
                }
                // The blend only moves the nodes along its curve; the plain lot cage is linear and keeps them apart.
                else if (!ReferenceEquals(context.Ground, context.Lot) &&
                         TryDeform(original, context, context.Lot, out deformed, out _, out _))
                {
                    Mod.Log.Info($"Area {i} of {source.name} would fold with blending " +
                                 $"(contacts {contactsBefore} -> {contactsAfter}); follows the lot cage instead.");
                    result[i] = deformed;
                    deformedCount++;
                }
                else
                {
                    Mod.Log.Warn($"Area {i} of {source.name} would fold over itself " +
                                 $"(contacts {contactsBefore} -> {contactsAfter}); kept undeformed.");
                }
            }
            subAreas.m_SubAreas = result;
            return new AttachmentCount($"areas ({lotNodes} mesh nodes on the lot)", result.Length, deformedCount);
        }

        // Outlines may already touch themselves (holes via zero-width bridges); only new contacts are a fold.
        private static bool TryDeform(ObjectSubAreaInfo original, AttachmentContext context, IDeformation ground,
            out ObjectSubAreaInfo deformed, out int contactsBefore, out int contactsAfter)
        {
            var nodes = original.m_NodePositions;
            var positions = new float3[nodes.Length];
            var before = new float2[nodes.Length];
            var after = new float2[nodes.Length];
            for (int n = 0; n < nodes.Length; n++)
            {
                bool onGround = IsGround(original, n) || IsLotNode(original, n, context);
                float3 p = (onGround ? ground : context.Building).Apply(nodes[n], out _);
                if (onGround)
                    p.y = nodes[n].y; // projected onto the terrain anyway
                positions[n] = p;
                before[n] = nodes[n].xz;
                after[n] = p.xz;
            }
            deformed = null;
            contactsBefore = PolygonCheck.CountContacts(before);
            contactsAfter = PolygonCheck.CountContacts(after);
            if (contactsAfter > contactsBefore)
                return false;
            deformed = PrefabCloning.ShallowCopy(original);
            deformed.m_NodePositions = positions;
            return true;
        }

        private static int CountLotNodes(ObjectSubAreaInfo info, AttachmentContext context)
        {
            int count = 0;
            for (int n = 0; n < info.m_NodePositions.Length; n++)
                if (IsLotNode(info, n, context))
                    count++;
            return count;
        }

        private static bool IsGround(ObjectSubAreaInfo info, int node) =>
            info.m_ParentMeshes == null || node >= info.m_ParentMeshes.Length || info.m_ParentMeshes[node] < 0;

        // Assets pin grass and paving to the building's base mesh; at ground height they belong to the lot.
        private static bool IsLotNode(ObjectSubAreaInfo info, int node, AttachmentContext context) =>
            !IsGround(info, node) && context.Options.LotPropsFollowGround &&
            PropAnchor.AtGround(context.GroundY, info.m_NodePositions[node]);
    }
}
