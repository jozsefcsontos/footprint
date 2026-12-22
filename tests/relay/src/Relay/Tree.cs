using System.Collections;

namespace Relay;

// A type that is a collection of itself, like JToken : IEnumerable<JToken>: looking for entities in it must stop.
public class Tree : IEnumerable<Tree>
{
    public string Name { get; set; } = "";
    public IEnumerator<Tree> GetEnumerator() => Enumerable.Empty<Tree>().GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public class TreeController
{
    public string Rename(Tree tree)
    {
        tree.Name = "renamed";
        return tree.Name;
    }
}
