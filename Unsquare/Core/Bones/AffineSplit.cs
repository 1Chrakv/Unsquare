using System;
using Unity.Mathematics;

namespace Unsquare.Core.Bones
{
    /// <summary>Splits an affine map into an <see cref="AffinePose"/> by a singular value decomposition.</summary>
    public static class AffineSplit
    {
        private const float MinDeterminant = 1e-6f;
        private const int MaxSweeps = 32;

        /// <summary>L = U Σ Vᵀ from the eigenvectors of LᵀL; false for maps that fold, mirror or flatten.</summary>
        public static bool TrySplit(float4x4 affine, out AffinePose pose)
        {
            var linear = new float3x3(affine.c0.xyz, affine.c1.xyz, affine.c2.xyz);
            if (!(math.determinant(linear) > MinDeterminant))
            {
                pose = default;
                return false;
            }

            var normal = math.mul(math.transpose(linear), linear);
            var a = new double[3, 3];
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                a[r, c] = normal[c][r];
            var v = Jacobi(a);
            var vm = new float3x3(
                new float3((float)v[0, 0], (float)v[1, 0], (float)v[2, 0]),
                new float3((float)v[0, 1], (float)v[1, 1], (float)v[2, 1]),
                new float3((float)v[0, 2], (float)v[1, 2], (float)v[2, 2]));
            if (math.determinant(vm) < 0f)
                vm.c2 = -vm.c2;
            var sigma = math.sqrt(math.max(new float3((float)a[0, 0], (float)a[1, 1], (float)a[2, 2]), 1e-12f));
            var lv = math.mul(linear, vm);
            var um = Orthonormal(new float3x3(lv.c0 / sigma.x, lv.c1 / sigma.y, lv.c2 / sigma.z));
            vm = Orthonormal(vm);
            pose = new AffinePose(affine.c3.xyz, new quaternion(um), sigma, new quaternion(math.transpose(vm)));
            return true;
        }

        // Cyclic Jacobi on a symmetric matrix: leaves the eigenvalues on the diagonal, returns the eigenvectors.
        private static double[,] Jacobi(double[,] a)
        {
            var v = new double[3, 3] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
            for (int sweep = 0; sweep < MaxSweeps; sweep++)
            {
                if (a[0, 1] * a[0, 1] + a[0, 2] * a[0, 2] + a[1, 2] * a[1, 2] < 1e-18)
                    break;
                for (int pair = 0; pair < 3; pair++)
                {
                    int p = pair == 2 ? 1 : 0, q = pair == 0 ? 1 : 2;
                    if (Math.Abs(a[p, q]) < 1e-15)
                        continue;
                    double theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                    double t = (theta >= 0 ? 1 : -1) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                    double c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                    for (int k = 0; k < 3; k++)
                    {
                        double kp = a[k, p], kq = a[k, q];
                        a[k, p] = c * kp - s * kq;
                        a[k, q] = s * kp + c * kq;
                    }
                    for (int k = 0; k < 3; k++)
                    {
                        double pk = a[p, k], qk = a[q, k];
                        a[p, k] = c * pk - s * qk;
                        a[q, k] = s * pk + c * qk;
                    }
                    for (int k = 0; k < 3; k++)
                    {
                        double kp = v[k, p], kq = v[k, q];
                        v[k, p] = c * kp - s * kq;
                        v[k, q] = s * kp + c * kq;
                    }
                }
            }
            return v;
        }

        private static float3x3 Orthonormal(float3x3 m)
        {
            var x = math.normalize(m.c0);
            var y = math.normalize(m.c1 - math.dot(m.c1, x) * x);
            return new float3x3(x, y, math.cross(x, y));
        }
    }
}
