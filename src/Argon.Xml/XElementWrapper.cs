class XElementWrapper(XElement element) :
    XContainerWrapper(element),
    IXmlElement
{
    List<IXmlNode>? attributes;

    XElement Element => (XElement) WrappedNode!;

    public void SetAttributeNode(IXmlNode attribute)
    {
        var wrapper = (XObjectWrapper) attribute;
        Element.Add(wrapper.WrappedNode);
        attributes = null;
    }

    public override List<IXmlNode> Attributes
    {
        get
        {
            // attributes is read multiple times
            // cache results to prevent multiple reads which kills perf in large documents
            if (attributes == null)
            {
                if (Element.HasAttributes ||
                    HasImplicitNamespaceAttribute(NamespaceUri))
                {
                    attributes = [];
                    foreach (var attribute in Element.Attributes())
                    {
                        attributes.Add(new XAttributeWrapper(attribute));
                    }

                    // ensure elements created with a namespace but no namespace attribute are converted correctly
                    // e.g. new XElement("{http://example.com}MyElement");
                    var namespaceUri = NamespaceUri;
                    if (HasImplicitNamespaceAttribute(namespaceUri))
                    {
                        attributes.Insert(0, new XAttributeWrapper(new("xmlns", namespaceUri)));
                    }
                }
                else
                {
                    attributes = XmlNodeConverter.EmptyChildNodes;
                }
            }

            return attributes;
        }
    }

    bool HasImplicitNamespaceAttribute(string namespaceUri)
    {
        var parent = Element.Parent;
        if (!Element.HasAttributes &&
            parent?.Name.NamespaceName == namespaceUri)
        {
            return false;
        }

        if (Element.Attribute("xmlns") != null)
        {
            return false;
        }

        if (HasPrefix(Element))
        {
            return false;
        }

        return GetDefaultNamespace(parent) != namespaceUri;
    }

    static bool HasPrefix(XElement element)
    {
        var namespaceUri = element.Name.NamespaceName;
        return namespaceUri.Length > 0 &&
               !element.GetPrefixOfNamespace(namespaceUri).IsNullOrEmpty();
    }

    // the default namespace that is written for the content of an element, so including the implicit ones.
    // XElement.GetDefaultNamespace only returns those that have an attribute
    static string GetDefaultNamespace(XElement? element)
    {
        while (element != null)
        {
            if (element.Attribute("xmlns") is { } declaration)
            {
                return declaration.Value;
            }

            if (!HasPrefix(element))
            {
                return element.Name.NamespaceName;
            }

            element = element.Parent;
        }

        return string.Empty;
    }

    public override IXmlNode AppendChild(IXmlNode newChild)
    {
        var result = base.AppendChild(newChild);
        attributes = null;
        return result;
    }

    public override string Value
    {
        get => Element.Value;
        set => Element.Value = value;
    }

    public override string LocalName => Element.Name.LocalName;

    public override string NamespaceUri => Element.Name.NamespaceName;

    public string? GetPrefixOfNamespace(string namespaceUri) =>
        Element.GetPrefixOfNamespace(namespaceUri);

    public string? GetNamespaceOfPrefix(string prefix)
    {
        if (prefix.Length == 0)
        {
            return Element.GetDefaultNamespace().NamespaceName;
        }

        return Element.GetNamespaceOfPrefix(prefix)?.NamespaceName;
    }

    public bool IsEmpty => Element.IsEmpty;
}