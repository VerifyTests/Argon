interface IXmlElement :
    IXmlNode
{
    void SetAttributeNode(IXmlNode attribute);
    string? GetPrefixOfNamespace(string namespaceUri);
    string? GetNamespaceOfPrefix(string prefix);
    bool IsEmpty { get; }
}