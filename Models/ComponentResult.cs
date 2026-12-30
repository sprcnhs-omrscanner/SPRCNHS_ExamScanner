namespace OMR_Form.Services
{
    public sealed record ComponentResult(
        string Name, double Weight, double? Percent, int Assessments, double ScoreSum, double TotalSum);
}
