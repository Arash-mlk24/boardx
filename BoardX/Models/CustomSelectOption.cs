namespace BoardX.Models;

public class CustomSelectOption<TValue>
{
    public TValue? Value { get; set; }
    public string Label { get; set; } = string.Empty;
    public string SubLabel { get; set; } = string.Empty;
}
