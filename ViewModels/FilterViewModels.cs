namespace ClothingStore.ViewModels
{
    public record FilterOption(int Id, string Name);

    // One checkbox group in the filter drawer. Param is the query-string name (fabricId, patternId ...).
    public record FilterGroupViewModel(string Title, string Param, List<FilterOption> Options, List<int> Selected);

    // The four attribute filters chosen on the Shop page.
    public record ProductAttributeFilter(List<int> FabricIds, List<int> PatternIds, List<int> StyleIds, List<int> FitIds);
}