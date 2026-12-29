interface IXmlNode
{
    XmlNodeType NodeType { get; }
    string LocalName { get; }
    List<IXmlNode> ChildNodes { get; }

    // does not wrap the other children, unlike ChildNodes, which starts again after each one that is added
    IXmlNode? LastChild { get; }
    List<IXmlNode> Attributes { get; }
    IXmlNode? ParentNode { get; }
    [StringSyntax("*")]
    string Value { get; set; }
    IXmlNode AppendChild(IXmlNode newChild);
    string? NamespaceUri { get; }
    object? WrappedNode { get; }
}