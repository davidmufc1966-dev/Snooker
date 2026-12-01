namespace SnookerPhysics;

/// <summary>
/// Small maths helpers for polynomials (expressions like c0 + c1 x t + c2 x t^2 + ...).
/// The gap between two moving balls follows a polynomial with powers up to t^4, and we
/// need to know the first moment it reaches zero.
///
/// The method: a curve can only cross zero once between two of its turning points, so we
/// find the turning points first, then home in on the crossing between them by repeatedly
/// halving the interval. This is slow-but-sure and always gives the same answer.
/// </summary>
internal static class Polynomial
{
    /// <summary>Value of the polynomial at time t. coefficients[k] multiplies t to the power k.</summary>
    public static double Evaluate(double[] coefficients, double t)
    {
        double value = 0.0;
        for (int k = coefficients.Length - 1; k >= 0; k--)
            value = value * t + coefficients[k];
        return value;
    }

    /// <summary>The polynomial describing the slope of the given one.</summary>
    public static double[] Derivative(double[] coefficients)
    {
        if (coefficients.Length <= 1) return Array.Empty<double>();
        var result = new double[coefficients.Length - 1];
        for (int k = 1; k < coefficients.Length; k++)
            result[k - 1] = k * coefficients[k];
        return result;
    }

    /// <summary>
    /// The first time in [0, end] at which the polynomial comes down to zero, having been
    /// above <paramref name="mustStartAbove"/> at the start of that downhill stretch.
    /// Returns infinity if that never happens.
    /// </summary>
    public static double FirstDownwardCrossing(double[] coefficients, double end, double mustStartAbove)
    {
        List<double> turningPoints = Roots(Derivative(coefficients), 0.0, end);

        double a = 0.0;
        double valueAtA = Evaluate(coefficients, a);
        for (int i = 0; i <= turningPoints.Count; i++)
        {
            double b = i < turningPoints.Count ? turningPoints[i] : end;
            if (b <= a) continue;
            double valueAtB = Evaluate(coefficients, b);

            if (valueAtA > mustStartAbove && valueAtB <= 0.0)
                return Bisect(coefficients, a, b, positiveAtLow: true);

            a = b;
            valueAtA = valueAtB;
        }

        return double.PositiveInfinity;
    }

    /// <summary>All the times in [low, high] where the polynomial equals zero, in order.</summary>
    public static List<double> Roots(double[] coefficients, double low, double high)
    {
        var roots = new List<double>();

        int degree = coefficients.Length - 1;
        while (degree >= 0 && coefficients[degree] == 0.0) degree--;
        if (degree <= 0) return roots;

        if (degree == 1)
        {
            double root = -coefficients[0] / coefficients[1];
            if (root >= low && root <= high) roots.Add(root);
            return roots;
        }

        var trimmed = coefficients.Length == degree + 1 ? coefficients : coefficients[..(degree + 1)];
        List<double> turningPoints = Roots(Derivative(trimmed), low, high);

        double a = low;
        double valueAtA = Evaluate(trimmed, a);
        for (int i = 0; i <= turningPoints.Count; i++)
        {
            double b = i < turningPoints.Count ? turningPoints[i] : high;
            if (b <= a) continue;
            double valueAtB = Evaluate(trimmed, b);

            if (valueAtA == 0.0)
                AddIfNew(roots, a);
            else if ((valueAtA > 0.0) != (valueAtB > 0.0) && valueAtB != 0.0)
                AddIfNew(roots, Bisect(trimmed, a, b, positiveAtLow: valueAtA > 0.0));

            a = b;
            valueAtA = valueAtB;
        }

        if (valueAtA == 0.0) AddIfNew(roots, a);
        return roots;
    }

    private static void AddIfNew(List<double> roots, double root)
    {
        if (roots.Count == 0 || roots[^1] < root) roots.Add(root);
    }

    // Halve the interval until it cannot get any smaller. Returns the end of the final
    // interval on the far side of the crossing.
    private static double Bisect(double[] coefficients, double low, double high, bool positiveAtLow)
    {
        for (int i = 0; i < 200; i++)
        {
            double middle = low + 0.5 * (high - low);
            if (middle <= low || middle >= high) break;
            bool positive = Evaluate(coefficients, middle) > 0.0;
            if (positive == positiveAtLow) low = middle; else high = middle;
        }
        return high;
    }
}
