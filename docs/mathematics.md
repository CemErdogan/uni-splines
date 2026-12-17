---
title: Mathematics
nav_order: 14
---

# Mathematics

The methods the code uses. The measured errors are in the [accuracy table](performance.md#accuracy) and come from the project's tests, not from the cited papers. References are at the end.

Notation: `C(u)` is the cubic of one segment, `C'(u)` its derivative, `v(u) = |C'(u)|` the speed, `L` the segment length, `s(u)` the arc length from the segment start.

## One cubic per segment

Source: `SplineBuilder.cs`, `SplineEvaluator.cs`.

Every spline type is converted, whenever points change, to a cubic in power basis with `float4` coefficients:

```
C(u)  = c0 + c1 u + c2 u^2 + c3 u^3,     u in [0, 1]
C(u)  = (c0 + c1 u) + (c2 + c3 u) u^2    (Estrin's scheme [1])
C'(u) = c1 + 2 c2 u + 3 c3 u^2
```

A parameter is a `double` in the public API and a segment index plus a `float` u inside.

For a spline with n segments, `SampleMode.Parametric` maps a percent p to segment `floor(p n)` and `u = p n - segment`. `SampleMode.Uniform` maps `p` to the distance `p L_total` and then finds the segment and `u` from the length tables (below).

### Bézier

With `B0 = P_i`, `B1 = P_i + TangentOut_i`, `B2 = P_(i+1) + TangentIn_(i+1)`, `B3 = P_(i+1)`:

```
c0 = B0
c1 = 3 (B1 - B0)
c2 = 3 (B0 - 2 B1 + B2)
c3 = B3 - B0 + 3 (B1 - B2)
```

If both shaping tangents are zero, the segment is `c0 = B0`, `c1 = B3 - B0`, `c2 = c3 = 0`, a constant-speed line.

### Catmull-Rom

The knot interval is `d_i = |P_(i+1) - P_i|^alpha`, as in Yuksel, Schaefer and Keyser [2]. The exponent alpha is `KnotParameterization`: 0 is uniform, 0.5 centripetal (default) and 1 chordal. With the secant slopes `v_i = (P_(i+1) - P_i) / d_i`, the tangent at `P_i` is

```
x'_i = (d_i v_(i-1) + d_(i-1) v_i) / (d_(i-1) + d_i)
```

Expanding `B1` gives the Bézier control point of Eq. (2) in [2]. The segment is converted to Bézier form with

```
B1 = P_i     + d_i x'_i     / 3
B2 = P_(i+1) - d_i x'_(i+1) / 3
```

and then to power basis as above. For alpha = 0 every `d` is 1 and `B1 = P_i + (P_(i+1) - P_(i-1)) / 6`, the usual uniform handle. An interval of zero length is guarded by a floor on its squared length. On an open spline the missing neighbours are reflected: `P_(-1) = 2 P_0 - P_1` and the same at the other end.

With alpha above 0 the speed jumps at joints by the ratio of neighbouring intervals, but the direction stays continuous. Constant-speed movement goes through arc length.

### Uniform B-spline

For four consecutive points `p0 .. p3`:

```
c0 = (p0 + 4 p1 + p2) / 6
c1 = (p2 - p0) / 2
c2 = (p0 - 2 p1 + p2) / 2
c3 = (p3 - p0 + 3 (p1 - p2)) / 6
```

The same reflected end points are used, so an open spline starts at its first point.

### Linear

```
c0 = P_i,   c1 = P_(i+1) - P_i,   c2 = c3 = 0
```

## Arc length

Source: `ArcLength.cs`, `ArcTableBuilder.cs`, `SplineLocator.cs`.

The squared speed is a quartic: with `a = c1`, `b = 2 c2`, `c = 3 c3`,

```
v(u)^2 = q0 + q1 u + q2 u^2 + q3 u^3 + q4 u^4
q0 = a.a   q1 = 2 a.b   q2 = b.b + 2 a.c   q3 = 2 b.c   q4 = c.c
L = integral from 0 to 1 of v(u) du
```

The code integrates with Gauss-Legendre quadrature [3]:

```
integral from a to b of f(u) du  ~  (b - a)/2 * sum_i w_i f( (a+b)/2 + (b-a)/2 * x_i )
```

Smooth segments first use a fixed float Gauss rule. The adaptive rule below is the fallback, and the length error of the float rule stays under 1e-6 relative.

The adaptive rule:

1. Cut the segment into four pieces. Near a point where the speed is low (squared speed under 1/16 of the largest sampled value), the pieces next to it are cut finer.
2. For each piece compute G5, the 5-point rule on the whole piece, and G4h, the sum of two 4-point rules on its halves.
3. If `|G5 - G4h| <= 1e-6 * G4h`, accept G4h. Otherwise split the piece in two and repeat, to a depth of 6.
4. A segment with `c2 = c3 = 0` has the closed form `|c1|`.

Near-cusp segments are split at the speed minimum before integrating. Lengths are accumulated in `double` and stored as `float`.

### Distance to parameter

Each segment stores 8 cells that are uniform in arc length, with step `h = L / 8`. The node parameters `u_k` solve `s(u_k) = k h`, using a Newton and bisection hybrid on `F(u) = s(u) - s_k`, where `F'(u) = v(u)`, as described by Eberly [4]. Inside cell k, with `w = (s - s_k) / h` in [0, 1], the parameter is a cubic Hermite polynomial in `w`. It matches `u_k` and `u_(k+1)` and has the exact slope `du/dw = h / v(u)` at both ends:

```
d0 = h / v(u_k)
d1 = h / v(u_(k+1))
D  = u_(k+1) - u_k

u(w) = u_k + d0 w + (3 D - 2 d0 - d1) w^2 + (d0 + d1 - 2 D) w^3
```

A lookup is one table load and one Horner evaluation. The table is 8 cells of 4 floats plus length and flags. The record is 184 bytes per segment. In a container with only mesh generators that read no distances the cells stay unbuilt (`SegmentArc.NoCells`) until the first distance query. A cell is flagged when the node speed at either end is under 1% of the mean speed (the mean is `L`, because `u` runs over [0, 1]), when the minimum of the speed lies inside the cell and is under 1% of `L`, or when the fit misses one of three check points inside the cell by more than `1e-5 L`. A flagged cell is solved exactly on every query with the Newton and bisection hybrid. If `RefineArcLength` is on, every lookup in a cell that is not flagged gets one more Newton step:

```
u  <-  u - (s(u) - s*) / v(u)
```

A cumulative distance table and a bucket table map a distance to its segment in constant time. Movers keep their segment index between frames, so the search is zero or one step.

## Sample counts

Source: `SampleBaker.cs`.

In `SampleMode.Adaptive` the number of samples in a segment is

```
count = clamp( ceil(turning angle of the control polygon / AdaptiveAngle), 1, SampleRate )
```

The turning angle is the sum of the angles between the three edges of the segment's Bézier control polygon. `Parametric` and `Uniform` use `SampleRate` samples per segment.

## Frames

Source: `SplineEvaluator.cs`, `SplineMath.cs`, `FrameTransport.cs`.

### Interpolated frames

The authored normals of the two points of a segment are blended (with an optional ease) and made perpendicular to the forward vector `f = C'(u) / |C'(u)|`:

```
n  = lerp(n0, n1, ease(u))
up = (n - (n . f) f) / | n - (n . f) f |
```

If the result is degenerate, a branch-free orthonormal basis built from `f` is used (the branch-free sign construction of Duff and others [8], their Listing 3). Where `C'(u)` is zero or too small, the forward vector comes from the second derivative, then from `c1 + c2 + c3`, then from a fallback axis.

### Minimal twist

`FrameMode.MinimalTwist` uses a rotation-minimising frame computed by double reflection [5]. For a step from `u_j` to `u_(j+1)`, with chord `r = C(u_(j+1)) - C(u_j)`, tangents `t_j` and `t_(j+1)`, and the up vector `U_j`:

```
U_L = U_j - (2 / (r.r)) (r . U_j) r
t_L = t_j - (2 / (r.r)) (r . t_j) r
v2  = t_(j+1) - t_L
U_(j+1) = U_L - (2 / (v2.v2)) (v2 . U_L) v2
```

If the chord is too short, the previous tangent is used as the reflection vector. If `v2` is too short, the second reflection is skipped.

Each segment is built on its own. The start frame is the authored normal at the first point, made perpendicular to the forward vector. The number of steps is the turning angle divided by 15 degrees, at most 16. After transporting to u = 1, the code measures the twist between the transported vector `T` and the authored end normal `N`:

```
theta = atan2( N . (f x T), N . T )
```

The up vector at `u` is the transported vector turned about `f` by `theta * ease(u)`, so the frame matches the authored normals at every point. A moved point rebuilds only its own segments, and a closed spline needs no extra pass. Near cusps the frame error rises, and tangent corners still make the frame jump.

## Nearest point

Source: `ProjectionSearch.cs`, `SplineProjection.cs`, `SegmentBounds.cs`.

For a query position `q`, work in coordinates relative to `q`. A Bézier curve lies inside the convex hull of its control points, so the squared distance from the origin to the axis-aligned box of a piece's four control points is a lower bound on the squared distance to every point of the piece.

1. Each segment has a stored box of its control points, and every 32 consecutive segments have a merged box. The block with the nearest merged box is searched first. Other blocks are skipped when their box is not nearer than the best result so far.
2. Inside a block, segments are visited in order of increasing bound. A segment is skipped when its bound is not below the best squared distance.
3. A segment is searched depth first with a stack. A piece is split at its middle by de Casteljau subdivision. The child with the smaller bound is visited first, and any piece with a bound not below the best result is dropped.
4. A piece whose parameter width is at most 1/8 of the segment is a leaf. It starts Newton's method at the foot of the perpendicular from `q` to its chord.

Newton's method minimises `D(u) = |C(u) - q|^2 / 2`:

```
g = (C - q) . C'
H = |C'|^2 + (C - q) . C''
u <- clamp( u - g / H )         if H > 1e-3 |C'|^2
u <- clamp( u - g / |C'|^2 )    otherwise (Gauss-Newton)
```

The step is halved up to 4 times if the distance grows. There are at most 8 steps, and the iteration stops when the step is below 1e-7. A straight segment has a closed-form foot point.

`ProjectNear` takes the previous parameter as a hint. It refines the hint (and the neighbouring segment if the hint sits on a joint), adds it as a candidate, and prefers it when its distance is within `1e-5` relative and `1e-6` of the scale of the best distance. This hysteresis stops a tracker from flipping between two almost equally near branches. Wang, Kearney and Atkinson [6] describe closest-point queries with Newton iteration, quadratic minimisation and initial guesses from the previous time step. The bounding search is not from that paper.

## Surface fill

Source: `EarClipping.cs`, `SurfaceMeshJob.cs`.

`SplineSurface` takes the outline samples, computes their centre `c` and the plane normal by Newell's method,

```
n ~ sum over i of (p_i - c) x (p_(i+1) - c)
```

(flipped to agree with the sum of the sample up vectors), projects the points on the plane and triangulates them by ear clipping [7]:

1. Remove consecutive duplicate points (distance under 1e-6 of the extent).
2. Compute the signed area, which gives the orientation sign.
3. For each vertex, compute the sine of the turn angle `sign * (e1 x e2) / (|e1| |e2|)`. A vertex is convex when the sine is above 1e-6, flat when its magnitude is at most 1e-6, and reflex otherwise. The outline is a doubly linked list of vertex indices.
4. Walk the list. A flat vertex is removed. A convex vertex is an ear, and is clipped with a triangle, when no reflex vertex lies inside the closed triangle (vertices that coincide with a triangle corner are ignored). Removing a vertex refreshes the convex or reflex flag of its two neighbours.
5. If a full pass finds no ear, the vertex with the largest turn is clipped. This happens on self-intersecting outlines, so the fill is best effort there.

The cost is O(n^2) in the worst case. Timings are on the [performance page](performance.md#meshes).

## The bend map

Source: `BendKernel.cs`, `SampleTrack.cs`, `ExtrudeDeform.cs`.

`SplineBender` and `SplineExtrude` move a vertex `(x, y, z)`, with `z` along the bend axis, to

```
Phi(x, y, z) = P(z) + sigma(z) ( x R(z) + y U(z) )
```

`P(z)` is a cubic Hermite curve between the two neighbouring samples `A` and `B`, with end tangents equal to each sample's forward vector times the chord length `|B - A|`. `R(z)` and `U(z)` are the normalised linear blends of the samples' right and up vectors, and `sigma(z)` is the blended point size (mixed with 1 by a per-object weight in the bender). The coordinate `z` is the distance along the samples when `Uniform` is on, and the sample percent otherwise. The Jacobian is

```
J = [ sigma R,  sigma U,  dPhi/dz ]       (columns)
```

where `dPhi/dz` includes the derivatives of `P`, `R`, `U` and `sigma`.

Normals use the cofactor matrix, computed with three cross products:

```
cof(J) = [ J1 x J2,  J2 x J0,  J0 x J1 ]  (columns)
n' = cof(J) n          cof(J)^T J = det(J) I
```

If `n . t = 0` for a tangent `t`, then `n' . (J t) = det(J) (n . t) = 0`, so the bent normal is perpendicular to the bent surface. The cofactor needs no inverse and stays finite when `J` is nearly singular. The sign is flipped when `det(J) < 0`, and the result is normalised. Tangents are mapped with `J`.

Accuracy follows the sample rate.

## SVG arcs

Source: `SvgPathBuilder.cs`.

The SVG importer converts elliptical arcs from endpoint to centre form as in appendix F.6 of the SVG 1.1 specification [9].

## References

1. Estrin's scheme. https://en.wikipedia.org/wiki/Estrin%27s_scheme
2. C. Yuksel, S. Schaefer, J. Keyser, "Parameterization and Applications of Catmull-Rom Curves", Computer-Aided Design 43(7), 2011. https://people.engr.tamu.edu/schaefer/research/cr_cad.pdf
3. Gaussian quadrature. https://en.wikipedia.org/wiki/Gaussian_quadrature
4. D. Eberly, "Moving Along a Curve with Specified Speed", Geometric Tools. https://www.geometrictools.com/Documentation/MovingAlongCurveSpecifiedSpeed.pdf
5. W. Wang, B. Jüttler, D. Zheng, Y. Liu, "Computation of Rotation Minimizing Frames", ACM Transactions on Graphics 27(1), 2008. https://doi.org/10.1145/1330511.1330513
6. H. Wang, J. Kearney, K. Atkinson, "Robust and Efficient Computation of the Closest Point on a Spline Curve", Curve and Surface Design: Saint-Malo 2002, pp. 397 to 405. http://homepage.divms.uiowa.edu/~kearney/pubs/CurvesAndSufacesClosestPoint.pdf
7. D. Eberly, "Triangulation by Ear Clipping", Geometric Tools. https://www.geometrictools.com/Documentation/TriangulationByEarClipping.pdf
8. T. Duff, J. Burgess, P. Christensen, C. Hery, A. Kensler, M. Liani, R. Villemin, "Building an Orthonormal Basis, Revisited", Journal of Computer Graphics Techniques 6(1), 2017. https://jcgt.org/published/0006/01/01/paper.pdf
9. W3C, "Scalable Vector Graphics (SVG) 1.1", appendix F.6, elliptical arc conversion. https://www.w3.org/TR/SVG11/implnote.html
