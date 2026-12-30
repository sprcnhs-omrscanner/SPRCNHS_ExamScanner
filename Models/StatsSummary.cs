using System.Globalization;

namespace OMR_Form.Services
{
    public sealed record StatsSummary(
        int Count, double Sum, double Mean, double Median,
        IReadOnlyList<double> Modes, int ModeFrequency,
        double Min, double Max, double Range,
        double StdDevSample, double StdDevPopulation);
}
