// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using System;
using UnityEngine;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GPhys.Types
{
    public static unsafe class MathLib
    {
        // Constants
        public const float M_PI = 3.14159265358979323846f;
        public const float M_PI_F = M_PI;
        public const int SIN_TABLE_SIZE = 256;
        public const float FTOIBIAS = 12582912f;
        public const float EQUAL_EPSILON = 0.001f;
        public static readonly Vector3 vec3_origin = Vector3.zero;
        public static readonly Vector3 vec3_invalid = new Vector3(float.NaN, float.NaN, float.NaN);
        public static readonly Quaternion quat_identity = Quaternion.identity;
        public static readonly Vector3 vec3_angle = Vector3.zero;
        public static bool s_bMathlibInitialized = false;

        // For table-based trig if desired (not filled by default)
        public static float[] SinCosTable = new float[SIN_TABLE_SIZE];

        // nanmask equivalent: use BitConverter single to int reinterpret
        public static readonly int nanmask = 0x7F800000;

        // Utility reinterpret helpers
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int FloatToIntBits(float f) => BitConverter.SingleToInt32Bits(f);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float IntBitsToFloat(int i) => BitConverter.Int32BitsToSingle(i);

        // Clamp single float
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float clamp(float val, float minVal, float maxVal)
        {
            if (maxVal < minVal) return maxVal;
            if (val < minVal) return minVal;
            if (val > maxVal) return maxVal;
            return val;
        }

        // Generic Clamp
        public static T clamp<T>(T val, T minVal, T maxVal) where T : IComparable<T>
        {
            if (maxVal.CompareTo(minVal) < 0) return maxVal;
            if (val.CompareTo(minVal) < 0) return minVal;
            if (val.CompareTo(maxVal) > 0) return maxVal;
            return val;
        }

        // Smallest/Largest power of two helpers
        public static uint SmallestPowerOfTwoGreaterOrEqual(uint x)
        {
            if (x == 0) return 0;
            x -= 1;
            x |= x >> 1;
            x |= x >> 2;
            x |= x >> 4;
            x |= x >> 8;
            x |= x >> 16;
            return x + 1;
        }

        public static uint LargestPowerOfTwoLessThanOrEqual(uint x)
        {
            if (x >= 0x80000000u) return 0x80000000u;
            return SmallestPowerOfTwoGreaterOrEqual(x + 1) >> 1;
        }

        // Dot product for arrays (vec_t floats)
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float DotProduct(float* v1, float* v2) => v1[0] * v2[0] + v1[1] * v2[1] + v1[2] * v2[2];

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float DotProduct(Vector3 a, Vector3 b)
        {
            return a.x * b.x + a.y * b.y + a.z * b.z;
        }

        // Vector helpers for raw arrays
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void VectorSubtract(float* a, float* b, float* c)
        {
            c[0] = a[0] - b[0];
            c[1] = a[1] - b[1];
            c[2] = a[2] - b[2];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void VectorAdd(float* a, float* b, float* c)
        {
            c[0] = a[0] + b[0];
            c[1] = a[1] + b[1];
            c[2] = a[2] + b[2];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void VectorCopy(float* a, float* b)
        {
            b[0] = a[0]; b[1] = a[1]; b[2] = a[2];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void VectorClear(float* a) { a[0] = a[1] = a[2] = 0f; }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float VectorMaximum(float* v) => Math.Max(v[0], Math.Max(v[1], v[2]));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float VectorMaximum(Vector3 v) => Math.Max(v.x, Math.Max(v.y, v.z));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void VectorScale(float* input, float scale, float* output)
        {
            output[0] = input[0] * scale;
            output[1] = input[1] * scale;
            output[2] = input[2] * scale;
        }

        // Vector fill / negate
        public static void VectorFill(float* a, float b) { a[0] = a[1] = a[2] = b; }
        public static void VectorNegate(float* a) { a[0] = -a[0]; a[1] = -a[1]; a[2] = -a[2]; }

        // VectorMA (multiply-add)
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void VectorMAInline(float* start, float scale, float* direction, float* dest)
        {
            dest[0] = start[0] + direction[0] * scale;
            dest[1] = start[1] + direction[1] * scale;
            dest[2] = start[2] + direction[2] * scale;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void VectorMAInline(Vector3 start, float scale, Vector3 direction, out Vector3 dest)
        {
            dest.x = start.x + direction.x * scale;
            dest.y = start.y + direction.y * scale;
            dest.z = start.z + direction.z * scale;
        }

        public static int VectorCompare(float* v1, float* v2)
        {
            const float eps = 1e-6f;
            return (Math.Abs(v1[0] - v2[0]) < eps && Math.Abs(v1[1] - v2[1]) < eps && Math.Abs(v1[2] - v2[2]) < eps) ? 1 : 0;
        }

        public static float VectorLength(float* v)
        {
            return Mathf.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2] + float.Epsilon);
        }

        public static void CrossProduct(float* v1, float* v2, float* cross)
        {
            cross[0] = v1[1] * v2[2] - v1[2] * v2[1];
            cross[1] = v1[2] * v2[0] - v1[0] * v2[2];
            cross[2] = v1[0] * v2[1] - v1[1] * v2[0];
        }

        public static bool VectorsEqual(float* v1, float* v2)
        {
            const float eps = 1e-6f;
            return Math.Abs(v1[0] - v2[0]) < eps && Math.Abs(v1[1] - v2[1]) < eps && Math.Abs(v1[2] - v2[2]) < eps;
        }

        public static float RoundInt(float inVal)
        {
            return Mathf.Floor(inVal + 0.5f);
        }

        public static int Q_log2(int val)
        {
            if (val <= 0) return -1;
            return 31 - LeadingZeroCount((uint)val);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int LeadingZeroCount(uint x)
        {
            if (x == 0) return 32;
            int count = 0;
            while ((x & 0x80000000) == 0)
            {
                count++;
                x <<= 1;
            }
            return count;
        }

        // Table trig approximations if desired
        public static float TableCos(float theta)
        {
            int idx;
            float ftmp = theta * ((float)SIN_TABLE_SIZE / (2.0f * M_PI)) + (FTOIBIAS + (SIN_TABLE_SIZE / 4));
            idx = FloatToIntBits(ftmp) & (SIN_TABLE_SIZE - 1);
            return SinCosTable[idx];
        }

        public static float TableSin(float theta)
        {
            int idx;
            float ftmp = theta * ((float)SIN_TABLE_SIZE / (2.0f * M_PI)) + FTOIBIAS;
            idx = FloatToIntBits(ftmp) & (SIN_TABLE_SIZE - 1);
            return SinCosTable[idx];
        }

        // Square
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T Square<T>(T a) where T : struct
        {
            // Only for numeric primitive types - provide common float/double/int overloads
            if (typeof(T) == typeof(float))
            {
                float v = (float)(object)a;
                return (T)(object)(v * v);
            }
            if (typeof(T) == typeof(double))
            {
                double v = (double)(object)a;
                return (T)(object)(v * v);
            }
            if (typeof(T) == typeof(int))
            {
                int v = (int)(object)a;
                return (T)(object)(v * v);
            }
            throw new InvalidOperationException("Square<T> only supports float/double/int");
        }

        // Matrix3x4 equivalent (struct inside single-file requirement)
        [StructLayout(LayoutKind.Sequential)]
        public struct Matrix3x4
        {
            public float m00, m01, m02, m03;
            public float m10, m11, m12, m13;
            public float m20, m21, m22, m23;

            // Replace the indexer in Matrix3x4:
            public float this[int r, int c]
            {
                get
                {
                    switch (r * 4 + c)
                    {
                        case 0: return m00;
                        case 1: return m01;
                        case 2: return m02;
                        case 3: return m03;
                        case 4: return m10;
                        case 5: return m11;
                        case 6: return m12;
                        case 7: return m13;
                        case 8: return m20;
                        case 9: return m21;
                        case 10: return m22;
                        case 11: return m23;
                        default: throw new IndexOutOfRangeException();
                    }
                }
                set
                {
                    switch (r * 4 + c)
                    {
                        case 0: m00 = value; break;
                        case 1: m01 = value; break;
                        case 2: m02 = value; break;
                        case 3: m03 = value; break;
                        case 4: m10 = value; break;
                        case 5: m11 = value; break;
                        case 6: m12 = value; break;
                        case 7: m13 = value; break;
                        case 8: m20 = value; break;
                        case 9: m21 = value; break;
                        case 10: m22 = value; break;
                        case 11: m23 = value; break;
                        default: throw new IndexOutOfRangeException();
                    }
                }
            }

            public float[] Base()
            {
                return new float[12] { m00, m01, m02, m03, m10, m11, m12, m13, m20, m21, m22, m23 };
            }

            public void Init(Vector3 xAxis, Vector3 yAxis, Vector3 zAxis, Vector3 origin)
            {
                m00 = xAxis.x; m01 = yAxis.x; m02 = zAxis.x; m03 = origin.x;
                m10 = xAxis.y; m11 = yAxis.y; m12 = zAxis.y; m13 = origin.y;
                m20 = xAxis.z; m21 = yAxis.z; m22 = zAxis.z; m23 = origin.z;
            }

            public void Invalidate()
            {
                float nan = float.NaN;
                m00 = m01 = m02 = m03 =
                m10 = m11 = m12 = m13 =
                m20 = m21 = m22 = m23 = nan;
            }
        }

        // Matrix helpers
        public static void MatrixGetColumn(in Matrix3x4 inMat, int column, out Vector3 outVec)
        {
            switch (column)
            {
                case 0:
                    outVec = new Vector3(inMat.m00, inMat.m10, inMat.m20);
                    break;
                case 1:
                    outVec = new Vector3(inMat.m01, inMat.m11, inMat.m21);
                    break;
                case 2:
                    outVec = new Vector3(inMat.m02, inMat.m12, inMat.m22);
                    break;
                case 3:
                    outVec = new Vector3(inMat.m03, inMat.m13, inMat.m23);
                    break;
                default:
                    throw new IndexOutOfRangeException();
            }
        }

        public static void MatrixSetColumn(in Vector3 inVec, int column, ref Matrix3x4 outMat)
        {
            switch (column)
            {
                case 0:
                    outMat.m00 = inVec.x; outMat.m10 = inVec.y; outMat.m20 = inVec.z;
                    break;
                case 1:
                    outMat.m01 = inVec.x; outMat.m11 = inVec.y; outMat.m21 = inVec.z;
                    break;
                case 2:
                    outMat.m02 = inVec.x; outMat.m12 = inVec.y; outMat.m22 = inVec.z;
                    break;
                case 3:
                    outMat.m03 = inVec.x; outMat.m13 = inVec.y; outMat.m23 = inVec.z;
                    break;
                default:
                    throw new IndexOutOfRangeException();
            }
        }

        public static void MatrixPosition(in Matrix3x4 matrix, out Vector3 position) => MatrixGetColumn(matrix, 3, out position);
        public static void MatrixSetTranslation(in Vector3 inVec, ref Matrix3x4 outMat) => MatrixSetColumn(inVec, 3, ref outMat);

        // Matrix multiply (ConcatTransforms)
        public static void ConcatTransforms(in Matrix3x4 a, in Matrix3x4 b, out Matrix3x4 outMat)
        {
            outMat = new Matrix3x4();
            for (int r = 0; r < 3; ++r)
            {
                for (int c = 0; c < 4; ++c)
                {
                    float sum = 0f;
                    for (int k = 0; k < 3; ++k)
                    {
                        float aVal = a[r, k];
                        float bVal = b[k, c];
                        sum += aVal * bVal;
                    }
                    if (c == 3)
                    {
                        sum += a[r, 3];
                    }
                    outMat[r, c] = sum;
                }
            }
        }

        // Quaternion helpers: wrapping Unity's Quaternion for slerp and conversions
        public static void QuaternionSlerp(in Quaternion p, in Quaternion q, float t, out Quaternion qt)
        {
            qt = Quaternion.Slerp(p, q, t);
        }

        public static float QuaternionDotProduct(in Quaternion p, in Quaternion q)
        {
            return p.x * q.x + p.y * q.y + p.z * q.z + p.w * q.w;
        }

        public static float QuaternionNormalize(ref Quaternion q)
        {
            float mag = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (mag > 1e-8f)
            {
                float inv = 1f / mag;
                q.x *= inv; q.y *= inv; q.z *= inv; q.w *= inv;
            }
            return mag;
        }

        public static void AngleQuaternion(Vector3 anglesDeg, out Quaternion qt)
        {
            // Valve angles are pitch(X), yaw(Y), roll(Z) in degrees
            // Unity uses YXZ by default for Quaternion.Euler but we will match Valve by converting properly:
            // Valve: Q = Q_yaw * Q_pitch * Q_roll? We'll emulate using Euler with the same order they expect.
            qt = Quaternion.Euler(anglesDeg.x, anglesDeg.y, anglesDeg.z);
        }

        public static void QuaternionAngles(in Quaternion q, out Vector3 anglesDeg)
        {
            anglesDeg = q.eulerAngles;
        }

        // Matrix <-> Quaternion
        public static void QuaternionMatrix(in Quaternion q, out Matrix3x4 mat)
        {
            mat = new Matrix3x4();
            Matrix4x4 m = Matrix4x4.Rotate(q);
            // Copy top-left 3x3 and zero translation
            mat.m00 = m.m00; mat.m01 = m.m01; mat.m02 = m.m02; mat.m03 = 0f;
            mat.m10 = m.m10; mat.m11 = m.m11; mat.m12 = m.m12; mat.m13 = 0f;
            mat.m20 = m.m20; mat.m21 = m.m21; mat.m22 = m.m22; mat.m23 = 0f;
        }

        // AngleVectors (compute forward/right/up from Euler angles)
        public static void AngleVectors(Vector3 anglesDeg, out Vector3 forward, out Vector3 right, out Vector3 up)
        {
            Quaternion q = Quaternion.Euler(anglesDeg.x, anglesDeg.y, anglesDeg.z);
            forward = q * Vector3.forward;
            right = q * Vector3.right;
            up = q * Vector3.up;
        }

        public static void AngleVectors(Vector3 anglesDeg, out Vector3 forward)
        {
            Quaternion q = Quaternion.Euler(anglesDeg.x, anglesDeg.y, anglesDeg.z);
            forward = q * Vector3.forward;
        }

        // Vector transform (using 3x4)
        public static void VectorTransform(in Vector3 in1, in Matrix3x4 in2, out Vector3 outVec)
        {
            outVec.x = in2.m00 * in1.x + in2.m01 * in1.y + in2.m02 * in1.z + in2.m03;
            outVec.y = in2.m10 * in1.x + in2.m11 * in1.y + in2.m12 * in1.z + in2.m13;
            outVec.z = in2.m20 * in1.x + in2.m21 * in1.y + in2.m22 * in1.z + in2.m23;
        }

        public static void VectorITransform(in Vector3 in1, in Matrix3x4 in2, out Vector3 outVec)
        {
            // Inverse transform: out = R^T * (in - T)
            Vector3 v = in1 - new Vector3(in2.m03, in2.m13, in2.m23);
            outVec.x = in2.m00 * v.x + in2.m10 * v.y + in2.m20 * v.z;
            outVec.y = in2.m01 * v.x + in2.m11 * v.y + in2.m21 * v.z;
            outVec.z = in2.m02 * v.x + in2.m12 * v.y + in2.m22 * v.z;
        }

        public static void VectorRotate(in Vector3 in1, in Matrix3x4 in2, out Vector3 outVec)
        {
            outVec.x = in2.m00 * in1.x + in2.m01 * in1.y + in2.m02 * in1.z;
            outVec.y = in2.m10 * in1.x + in2.m11 * in1.y + in2.m12 * in1.z;
            outVec.z = in2.m20 * in1.x + in2.m21 * in1.y + in2.m22 * in1.z;
        }

        public static void VectorRotate(in Vector3 in1, in Quaternion in2, out Vector3 outVec)
        {
            outVec = in2 * in1;
        }

        // Angle helpers
        public static float anglemod(float a)
        {
            a = (360f / 65536f) * (((int)(a * (65536f / 360.0f))) & 65535);
            return a;
        }

        public static float RemapVal(float val, float A, float B, float C, float D)
        {
            if (A == B) return val >= B ? D : C;
            return C + (D - C) * (val - A) / (B - A);
        }

        public static float RemapValClamped(float val, float A, float B, float C, float D)
        {
            if (A == B) return val >= B ? D : C;
            float cVal = (val - A) / (B - A);
            cVal = clamp(cVal, 0.0f, 1.0f);
            return C + (D - C) * cVal;
        }

        // Lerp generic for numeric types (provide float and Vector3 overloads)
        public static T Lerp<T>(float flPercent, T A, T B)
        {
            if (typeof(T) == typeof(float))
            {
                float a = (float)(object)A;
                float b = (float)(object)B;
                return (T)(object)(a + (b - a) * flPercent);
            }
            if (typeof(T) == typeof(Vector3))
            {
                Vector3 a = (Vector3)(object)A;
                Vector3 b = (Vector3)(object)B;
                return (T)(object)Vector3.LerpUnclamped(a, b, flPercent);
            }
            throw new InvalidOperationException("Lerp<T> only supports float and Vector3 in this port.");
        }

        public static float Sqr(float f) => f * f;

        public static float FLerp(float f1, float f2, float i1, float i2, float x)
        {
            return f1 + (f2 - f1) * (x - i1) / (i2 - i1);
        }

        // Specialization for QAngle (Euler) using Quaternion slerp
        public static Vector3 LerpAngles(float flPercent, Vector3 q1, Vector3 q2)
        {
            if (q1 == q2) return q1;
            Quaternion src = Quaternion.Euler(q1);
            Quaternion dest = Quaternion.Euler(q2);
            Quaternion result = Quaternion.Slerp(src, dest, flPercent);
            return result.eulerAngles;
        }

        // V_swap and AVG
        public static void V_swap<T>(ref T x, ref T y) { T tmp = x; x = y; y = tmp; }
        public static T AVG<T>(T a, T b)
        {
            if (typeof(T) == typeof(float))
                return (T)(object)(((float)(object)a + (float)(object)b) / 2f);
            throw new InvalidOperationException("AVG<T> supports float only.");
        }

        // XYZ macro equivalent (format helper)
        public static string XYZ(Vector3 v) => $"{v.x} {v.y} {v.z}";

        public static float Sign(float x) => (x < 0.0f) ? -1.0f : 1.0f;

        // ClampArrayBounds implementation translated
        public static int ClampArrayBounds(int n, uint maxindex)
        {
            uint inrangemask = 0xFFFFFFFFu + (uint)((uint)n > maxindex ? 1u : 0u);
            uint lessthan0mask = 0xFFFFFFFFu + ((n >= 0) ? 1u : 0u);
            int result = (int)(inrangemask & (uint)n);
            result |= (int)(((~inrangemask) & (~lessthan0mask)) & maxindex);
            return result;
        }

        // Box on plane side macro and BoxOnPlaneSide implementation
        public struct cplane_t
        {
            public Vector3 normal;
            public float dist;
            public byte type;
            public byte signbits;
            public byte pad0, pad1;
        }

        public static int BoxOnPlaneSide(float[] emins, float[] emaxs, cplane_t plane)
        {
            if (plane.type < 3)
            {
                if (plane.dist <= emins[plane.type]) return 1;
                if (plane.dist >= emaxs[plane.type]) return 2;
                return 3;
            }
            return BoxOnPlaneSide(emins, emaxs, ref plane);
        }

        // Slower fallback
        public static int BoxOnPlaneSide(float[] emins, float[] emaxs, ref cplane_t plane)
        {
            // Use two corner test
            Vector3 corners0 = new Vector3(), corners1 = new Vector3();

            if (plane.normal.x < 0)
            {
                corners0.x = emins[0];
                corners1.x = emaxs[0];
            }
            else
            {
                corners1.x = emins[0];
                corners0.x = emaxs[0];
            }

            if (plane.normal.y < 0)
            {
                corners0.y = emins[1];
                corners1.y = emaxs[1];
            }
            else
            {
                corners1.y = emins[1];
                corners0.y = emaxs[1];
            }

            if (plane.normal.z < 0)
            {
                corners0.z = emins[2];
                corners1.z = emaxs[2];
            }
            else
            {
                corners1.z = emins[2];
                corners0.z = emaxs[2];
            }

            int sides = 0;
            float dist1 = Vector3.Dot(plane.normal, corners0) - plane.dist;
            if (dist1 >= 0f) sides = 1;
            float dist2 = Vector3.Dot(plane.normal, corners1) - plane.dist;
            if (dist2 < 0f) sides |= 2;
            return sides;
        }

        // Barycentric coords in 2D
        public static void GetBarycentricCoords2D(Vector2 A, Vector2 B, Vector2 C, Vector2 pt, out float[] bcCoords)
        {
            bcCoords = new float[3];
            float invTriArea = 1.0f / TriArea2DTimesTwo(A, B, C);
            bcCoords[0] = TriArea2DTimesTwo(B, C, pt) * invTriArea;
            bcCoords[1] = TriArea2DTimesTwo(C, A, pt) * invTriArea;
            bcCoords[2] = TriArea2DTimesTwo(A, B, pt) * invTriArea;
        }

        public static float TriArea2DTimesTwo(Vector2 A, Vector2 B, Vector2 C)
        {
            return ((B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x));
        }

        // QuickBox tests
        public static bool QuickBoxSphereTest(Vector3 vOrigin, float flRadius, Vector3 bbMin, Vector3 bbMax)
        {
            return vOrigin.x - flRadius < bbMax.x && vOrigin.x + flRadius > bbMin.x &&
                   vOrigin.y - flRadius < bbMax.y && vOrigin.y + flRadius > bbMin.y &&
                   vOrigin.z - flRadius < bbMax.z && vOrigin.z + flRadius > bbMin.z;
        }

        public static bool QuickBoxIntersectTest(Vector3 b1Min, Vector3 b1Max, Vector3 b2Min, Vector3 b2Max)
        {
            return b1Min.x < b2Max.x && b1Max.x > b2Min.x &&
                   b1Min.y < b2Max.y && b1Max.y > b2Min.y &&
                   b1Min.z < b2Max.z && b1Max.z > b2Min.z;
        }

        // Color clamp helpers
        public static void ColorClamp(ref Vector3 color)
        {
            float maxc = Math.Max(color.x, Math.Max(color.y, color.z));
            if (maxc > 1.0f)
            {
                float ooMax = 1.0f / maxc;
                color.x *= ooMax; color.y *= ooMax; color.z *= ooMax;
            }
            if (color.x < 0f) color.x = 0f;
            if (color.y < 0f) color.y = 0f;
            if (color.z < 0f) color.z = 0f;
        }

        public static void ColorClampTruncate(ref Vector3 color)
        {
            color.x = Mathf.Clamp01(color.x);
            color.y = Mathf.Clamp01(color.y);
            color.z = Mathf.Clamp01(color.z);
        }

        // Catmull-Rom spline
        public static void CatmullRomSpline(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, float t, out Vector3 output)
        {
            // standard Catmull-Rom
            float t2 = t * t;
            float t3 = t2 * t;

            // a little nasty but we can fix that later
            output = 0.5f * ((2f * p2) +
                (-p1 + p3) * t +
                (2f * p1 - 5f * p2 + 4f * p3 - p4) * t2 +
                (-p1 + 3f * p2 - 3f * p3 + p4) * t3);
        }

        // Hermite spline (vector)
        public static void HermiteSpline(Vector3 p1, Vector3 p2, Vector3 d1, Vector3 d2, float t, out Vector3 output)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            float h00 = 2 * t3 - 3 * t2 + 1;
            float h10 = t3 - 2 * t2 + t;
            float h01 = -2 * t3 + 3 * t2;
            float h11 = t3 - t2;
            output = h00 * p1 + h10 * d1 + h01 * p2 + h11 * d2;
        }

        // Quintic interpolating polynomial
        public static float QuinticInterpolatingPolynomial(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        // Exponential decay helpers
        public static float ExponentialDecay(float halflife, float dt)
        {
            return Mathf.Exp(-0.69314718f / halflife * dt);
        }

        public static float ExponentialDecay(float decayTo, float decayTime, float dt)
        {
            return Mathf.Exp(Mathf.Log(decayTo) / decayTime * dt);
        }

        public static float ExponentialDecayIntegral(float decayTo, float decayTime, float dt)
        {
            return (Mathf.Pow(decayTo, dt / decayTime) * decayTime - decayTime) / Mathf.Log(decayTo);
        }

        // SimpleSpline and remap
        public static float SimpleSpline(float value)
        {
            float valueSquared = value * value;
            return (3f * valueSquared - 2f * valueSquared * value);
        }

        public static float SimpleSplineRemapVal(float val, float A, float B, float C, float D)
        {
            if (A == B) return val >= B ? D : C;
            float cVal = (val - A) / (B - A);
            return C + (D - C) * SimpleSpline(cVal);
        }

        public static float SimpleSplineRemapValClamped(float val, float A, float B, float C, float D)
        {
            if (A == B) return val >= B ? D : C;
            float cVal = (val - A) / (B - A);
            cVal = clamp(cVal, 0f, 1f);
            return C + (D - C) * SimpleSpline(cVal);
        }

        // Round/Ceil/Floor conversions optimized for Unity Mono (no platform-specific intrinsics)
        public static int RoundFloatToInt(float f)
        {
            return Mathf.RoundToInt(f);
        }

        public static byte RoundFloatToByte(float f)
        {
            int r = RoundFloatToInt(f);
            return (byte)r;
        }

        public static uint RoundFloatToUnsignedLong(float f)
        {
            int r = RoundFloatToInt(f);
            if (r < 0) return 0u;
            return (uint)r;
        }

        public static int Float2Int(float a)
        {
            return (int)a;
        }

        public static int Floor2Int(float a)
        {
            return Mathf.FloorToInt(a);
        }

        public static int Ceil2Int(float a)
        {
            return Mathf.CeilToInt(a);
        }

        public static bool IsIntegralValue(float flValue, float flTolerance = 0.001f)
        {
            return Mathf.Abs(RoundFloatToInt(flValue) - flValue) < flTolerance;
        }

        // FastFToC and FastFloatToSmallInt approximate with bit-twiddle using BitConverter
        public static uint FastFToC(float c)
        {
            // assumes 0..1 range
            float val = c * 255.0f;
            int bits = BitConverter.SingleToInt32Bits(val + (1 << 23));
            return (uint)(bits & 255);
        }

        public static int FastFloatToSmallInt(float c)
        {
            int bits = BitConverter.SingleToInt32Bits(c + (3 << 22));
            return (bits & ((1 << 23) - 1)) - (1 << 22);
        }

        // ClampToMsec
        public static float ClampToMsec(float inVal)
        {
            int msec = Floor2Int(inVal * 1000.0f + 0.5f);
            return 0.001f * msec;
        }

        // Pack/Unpack normals: UBYTE4 and SHORT2, HEND3N
        public static float[] UnpackNormal_HEND3N(uint packed)
        {
            int[] temp = new int[3];
            temp[0] = (int)((packed >> 0) & 0x7ff);
            if ((temp[0] & 0x400) != 0) temp[0] = 2048 - temp[0];
            temp[1] = (int)((packed >> 11) & 0x7ff);
            if ((temp[1] & 0x400) != 0) temp[1] = 2048 - temp[1];
            temp[2] = (int)((packed >> 22) & 0x3ff);
            if ((temp[2] & 0x200) != 0) temp[2] = 1024 - temp[2];
            return new float[] { temp[0] * (1.0f / 1023.0f), temp[1] * (1.0f / 1023.0f), temp[2] * (1.0f / 511.0f) };
        }

        public static uint PackNormal_HEND3N(float nx, float ny, float nz)
        {
            int t0 = Float2Int(nx * 1023.0f);
            int t1 = Float2Int(ny * 1023.0f);
            int t2 = Float2Int(nz * 511.0f);
            uint packed = (uint)(((t2 & 0x3ff) << 22) | ((t1 & 0x7ff) << 11) | ((t0 & 0x7ff) << 0));
            return packed;
        }

        public static float[] UnpackNormal_SHORT2(uint packedNormal, bool bIsTangent = false)
        {
            short iX = (short)(packedNormal & 0x0000FFFF);
            short iY = (short)((packedNormal & 0xFFFF0000) >> 16);
            float zSign = +1;
            if (iX < 0) { zSign = -1; iX = (short)-iX; }
            float tSign = +1;
            if (iY < 0) { tSign = -1; iY = (short)-iY; }
            float nx = (iX - 16384.0f) / 16384.0f;
            float ny = (iY - 16384.0f) / 16384.0f;
            float nz = zSign * Mathf.Sqrt(Mathf.Max(0f, 1.0f - (nx * nx + ny * ny)));
            if (!bIsTangent) return new float[] { nx, ny, nz };
            return new float[] { nx, ny, nz, tSign };
        }

        public static uint PackNormal_SHORT2(float nx, float ny, float nz, float binormalSign = +1.0f)
        {
            float x = (nx + 1f) * 16384.0f;
            float y = (ny + 1f) * 16384.0f;
            x = Mathf.Clamp(x, 1f, 32767f);
            y = Mathf.Clamp(y, 1f, 32767f);
            if (nz < 0.0f) x = -x;
            y *= binormalSign;
            short sX = (short)x;
            short sY = (short)y;
            uint packed = (uint)((ushort)sX) | (uint)((uint)(ushort)sY << 16);
            return packed;
        }

        public static float[] UnpackNormal_UBYTE4(uint packedNormal, bool bIsTangent = false)
        {
            byte cX, cY;
            if (bIsTangent)
            {
                cX = (byte)(packedNormal >> 16);
                cY = (byte)(packedNormal >> 24);
            }
            else
            {
                cX = (byte)(packedNormal >> 0);
                cY = (byte)(packedNormal >> 8);
            }
            float x = cX - 128.0f;
            float y = cY - 128.0f;
            float zSignBit = x < 0 ? 1.0f : 0.0f;
            float tSignBit = y < 0 ? 1.0f : 0.0f;
            float zSign = -(2 * zSignBit - 1);
            float tSign = -(2 * tSignBit - 1);
            x = x * zSign - zSignBit;
            y = y * tSign - tSignBit;
            x = x - 64;
            y = y - 64;
            float xSignBit = x < 0 ? 1.0f : 0.0f;
            float ySignBit = y < 0 ? 1.0f : 0.0f;
            float xSign = -(2 * xSignBit - 1);
            float ySign = -(2 * ySignBit - 1);
            x = (x * xSign - xSignBit) / 63.0f;
            y = (y * ySign - ySignBit) / 63.0f;
            float z = 1.0f - x - y;
            float oolen = 1.0f / Mathf.Sqrt(x * x + y * y + z * z);
            x *= oolen * xSign;
            y *= oolen * ySign;
            z *= oolen * zSign;
            if (!bIsTangent) return new float[] { x, y, z };
            return new float[] { x, y, z, tSign };
        }

        public static uint PackNormal_UBYTE4(float nx, float ny, float nz, bool bIsTangent = false, float binormalSign = +1.0f)
        {
            float xSign = nx < 0f ? -1f : 1f;
            float ySign = ny < 0f ? -1f : 1f;
            float zSign = nz < 0f ? -1f : 1f;
            float tSign = binormalSign;
            float xSignBit = 0.5f * (1 - xSign);
            float ySignBit = 0.5f * (1 - ySign);
            float zSignBit = 0.5f * (1 - zSign);
            float tSignBit = 0.5f * (1 - binormalSign);
            float absX = xSign * nx;
            float absY = ySign * ny;
            float absZ = zSign * nz;
            float denom = absX + absY + absZ;
            if (denom == 0f) denom = 1f;
            float xbits = absX / denom;
            float ybits = absY / denom;
            xbits *= 63f; ybits *= 63f;
            xbits = xbits * xSign - xSignBit;
            ybits = ybits * ySign - ySignBit;
            xbits += 64f; ybits += 64f;
            xbits = xbits * zSign - zSignBit;
            ybits = ybits * tSign - tSignBit;
            xbits += 128f; ybits += 128f;
            byte cX = (byte)xbits;
            byte cY = (byte)ybits;
            uint packed = 0u;
            if (!bIsTangent)
                packed = (uint)(cX) | (uint)(cY << 8);
            else
                packed = (uint)(cX << 16) | (uint)(cY << 24);
            return packed;
        }

        // Simple helpers for nearest point to AABB
        public static float CalcSqrDistanceToAABB(Vector3 mins, Vector3 maxs, Vector3 point)
        {
            float sqrDist = 0f;
            if (point.x < mins.x) sqrDist += (mins.x - point.x) * (mins.x - point.x);
            if (point.x > maxs.x) sqrDist += (point.x - maxs.x) * (point.x - maxs.x);
            if (point.y < mins.y) sqrDist += (mins.y - point.y) * (mins.y - point.y);
            if (point.y > maxs.y) sqrDist += (point.y - maxs.y) * (point.y - maxs.y);
            if (point.z < mins.z) sqrDist += (mins.z - point.z) * (mins.z - point.z);
            if (point.z > maxs.z) sqrDist += (point.z - maxs.z) * (point.z - maxs.z);
            return sqrDist;
        }

        public static float CalcDistanceToAABB(Vector3 mins, Vector3 maxs, Vector3 point)
        {
            return Mathf.Sqrt(CalcSqrDistanceToAABB(mins, maxs, point));
        }

        public static void CalcClosestPointOnAABB(Vector3 mins, Vector3 maxs, Vector3 point, out Vector3 closestOut)
        {
            closestOut.x = Mathf.Clamp(point.x, mins.x, maxs.x);
            closestOut.y = Mathf.Clamp(point.y, mins.y, maxs.y);
            closestOut.z = Mathf.Clamp(point.z, mins.z, maxs.z);
        }

        public static void CalcSqrDistAndClosestPointOnAABB(Vector3 mins, Vector3 maxs, Vector3 point, out Vector3 closestOut, out float distSqrOut)
        {
            CalcClosestPointOnAABB(mins, maxs, point, out closestOut);
            Vector3 d = point - closestOut;
            distSqrOut = Vector3.Dot(d, d);
        }

        // Closest point on line segment and distances
        public static void CalcClosestPointOnLine(Vector3 P, Vector3 A, Vector3 B, out Vector3 closest, float[] tOut = null)
        {
            Vector3 AB = B - A;
            float ab2 = Vector3.Dot(AB, AB);
            float ap_ab = Vector3.Dot(P - A, AB);
            float t = ab2 > 0f ? ap_ab / ab2 : 0f;
            closest = A + AB * t;
            if (tOut != null && tOut.Length > 0) tOut[0] = t;
        }

        public static float CalcDistanceToLine(Vector3 P, Vector3 A, Vector3 B, float[] tOut = null)
        {
            CalcClosestPointOnLine(P, A, B, out Vector3 closest, tOut);
            return Vector3.Distance(P, closest);
        }

        public static float CalcDistanceSqrToLine(Vector3 P, Vector3 A, Vector3 B, float[] tOut = null)
        {
            CalcClosestPointOnLine(P, A, B, out Vector3 closest, tOut);
            Vector3 d = P - closest;
            return Vector3.Dot(d, d);
        }

        // Angle utilities
        public static float Approach(float target, float value, float speed)
        {
            float delta = target - value;
            if (delta > speed) return value + speed;
            if (delta < -speed) return value - speed;
            return target;
        }

        public static float ApproachAngle(float target, float value, float speed)
        {
            float delta = AngleDiff(target, value);
            if (delta > speed) delta = speed;
            if (delta < -speed) delta = -speed;
            return AngleNormalize(value + delta);
        }

        public static float AngleDiff(float destAngle, float srcAngle)
        {
            float diff = destAngle - srcAngle;
            while (diff > 180f) diff -= 360f;
            while (diff < -180f) diff += 360f;
            return diff;
        }

        public static float AngleDistance(float next, float cur) => AngleDiff(next, cur);

        public static float AngleNormalize(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }

        public static float AngleNormalizePositive(float angle)
        {
            angle = Mathf.Repeat(angle, 360f);
            return angle;
        }

        public static bool AnglesAreEqual(float a, float b, float tolerance = 0.0f)
        {
            return Mathf.Abs(AngleDiff(a, b)) <= tolerance;
        }

        // Utility: AlmostEqual floats using maxUlps via integer representation
        public static bool AlmostEqual(float a, float b, int maxUlps = 10)
        {
            int ai = FloatToIntBits(a);
            if (ai < 0) ai = int.MinValue - ai;
            int bi = FloatToIntBits(b);
            if (bi < 0) bi = int.MinValue - bi;
            return Math.Abs(ai - bi) <= maxUlps;
        }

        public static bool AlmostEqual(Vector3 a, Vector3 b, int maxUlps = 10)
        {
            return AlmostEqual(a.x, b.x, maxUlps) && AlmostEqual(a.y, b.y, maxUlps) && AlmostEqual(a.z, b.z, maxUlps);
        }

        // Initialization stub (fills sincos table)
        public static void MathLib_Init(float gamma = 2.2f, float texGamma = 2.2f, float brightness = 0.0f, int overbright = 2, bool bAllow3DNow = true, bool bAllowSSE = true, bool bAllowSSE2 = true, bool bAllowMMX = true)
        {
            if (s_bMathlibInitialized) return;
            for (int i = 0; i < SIN_TABLE_SIZE; ++i)
            {
                float angle = (i / (float)SIN_TABLE_SIZE) * 2f * M_PI_F;
                SinCosTable[i] = Mathf.Sin(angle); // table stores sine by default
            }
            s_bMathlibInitialized = true;
        }

        // End of MathLib
    }
}
