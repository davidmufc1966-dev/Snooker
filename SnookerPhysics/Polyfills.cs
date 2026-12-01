// Unity's flavour of .NET (.NET Standard 2.1) is missing one small marker type that the
// C# compiler needs for "record" types. Declaring it here fills the gap. It does nothing.
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit
    {
    }
}
