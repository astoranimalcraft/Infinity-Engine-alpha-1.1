using Infinity.Recast.Core.Numerics;

namespace Infinity.Recast.Detour.Crowd
{
    public class DtObstacleSegment
    {
        /** End points of the obstacle segment */
        public RcVec3f p = new RcVec3f();

        /** End points of the obstacle segment */
        public RcVec3f q = new RcVec3f();

        public bool touch;
    }
}