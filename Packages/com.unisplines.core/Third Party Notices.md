# Third party notices

This package contains no third-party source files or assets.

## Dreamteck Splines

UniSplines is an independent implementation. No Dreamteck code is copied. Many method and enum names, and some type names and method signatures, follow Dreamteck Splines on purpose, so moving a project is easier.

- Project: https://github.com/Dreamteck/splines
- License: Apache License 2.0, https://github.com/Dreamteck/splines/blob/main/LICENSE

## Maths

Some methods use formulas from the papers and articles below. Only the maths is used. No code is copied.

- Estrin's scheme, for polynomial evaluation. https://en.wikipedia.org/wiki/Estrin%27s_scheme
- C. Yuksel, S. Schaefer, J. Keyser, "Parameterization and Applications of Catmull-Rom Curves", Computer-Aided Design 43(7), 2011.
- Gaussian quadrature, for arc length. https://en.wikipedia.org/wiki/Gaussian_quadrature
- D. Eberly, "Moving Along a Curve with Specified Speed", Geometric Tools (CC BY 4.0). https://www.geometrictools.com/Documentation/MovingAlongCurveSpecifiedSpeed.pdf
- W. Wang, B. Jüttler, D. Zheng, Y. Liu, "Computation of Rotation Minimizing Frames", ACM Transactions on Graphics 27(1), 2008. https://doi.org/10.1145/1330511.1330513
- H. Wang, J. Kearney, K. Atkinson, "Robust and Efficient Computation of the Closest Point on a Spline Curve", Curve and Surface Design: Saint-Malo 2002.
- D. Eberly, "Triangulation by Ear Clipping", Geometric Tools (CC BY 4.0). https://www.geometrictools.com/Documentation/TriangulationByEarClipping.pdf
- T. Duff, J. Burgess, P. Christensen, C. Hery, A. Kensler, M. Liani, R. Villemin, "Building an Orthonormal Basis, Revisited", Journal of Computer Graphics Techniques 6(1), 2017 (CC BY-ND 3.0). The up vector in `SplineMath.PerpendicularUp` uses the formula from this paper. https://jcgt.org/published/0006/01/01/
- W3C, "Scalable Vector Graphics (SVG) 1.1", appendix F.6, for the elliptical arc conversion in the SVG importer. https://www.w3.org/TR/SVG11/implnote.html

## Unity

The line shader includes the URP shader library, or `UnityCG.cginc` in the built-in pipeline, from the user's project. It contains no copy of either.
