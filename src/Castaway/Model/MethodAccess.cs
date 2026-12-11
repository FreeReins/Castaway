namespace Castaway.Model;

/// <summary>Who can call a mapping's methods, with the values of the <c>MapperAccessibility</c> written into projects.</summary>
internal enum MethodAccess
{
    /// <summary>The assembly's default, or else public when every type the class maps is public.</summary>
    Default = 0,

    Public = 1,

    Internal = 2,
}
