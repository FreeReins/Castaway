namespace Castaway.Model;

/// <summary>A property of a nested object that <c>[MapFromParent]</c> fills from the object holding it.</summary>
/// <param name="Child">The property set on the nested object, such as <c>OrderId</c>.</param>
/// <param name="Parent">The property read from the object holding it, such as <c>Id</c>.</param>
internal sealed record ParentKey(string Child, string Parent);
