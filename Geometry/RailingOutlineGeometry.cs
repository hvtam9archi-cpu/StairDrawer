using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    // One closed zero-width polyline per physical member. Visibility uses masks, never Boolean unions.
    internal static class RailingOutlineGeometry
    {
        public static void Append(DrawingModel drawing, IReadOnlyList<PolylinePrimitive> members, bool foreground)
        {
            if (drawing == null) throw new ArgumentNullException(nameof(drawing));
            if (members == null) throw new ArgumentNullException(nameof(members));
            foreach (PolylinePrimitive member in members.OrderBy(m => m.RailingMember == RailingMemberType.Handrail ? 1 : 0))
            {
                if (member.GlobalWidth != 0) throw new ArgumentException("Cấu kiện lan can không được dùng Width.");
                var outline = new PolylinePrimitive(member.Vertices, true, member.LayerName,
                    drawOnTop: true, occludesBackground: foreground, railingMember: member.RailingMember, bulges: member.Bulges);
                drawing.Polylines.Add(outline);
                if (foreground) drawing.Wipeouts.Add(new WipeoutPrimitive(outline.FlattenedVertices(), outline.LayerName));
            }
        }
    }
}
