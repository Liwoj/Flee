using System;
using System.ComponentModel;

namespace Flee.Benchmarks;

// Expose Value only through TypeDescriptor so Flee cannot bind a CLR property.
[TypeDescriptionProvider(typeof(PropertyBag.Provider))]
public sealed class PropertyBag
{
    public sealed class Provider : TypeDescriptionProvider
    {
        private static readonly Descriptor s_descriptor = new();

        public override ICustomTypeDescriptor GetTypeDescriptor(Type objectType, object? instance) => s_descriptor;
    }

    private sealed class Descriptor : CustomTypeDescriptor
    {
        private static readonly PropertyDescriptorCollection s_properties =
            new(new PropertyDescriptor[] { new ValueDescriptor() }, true);

        public override PropertyDescriptorCollection GetProperties() => s_properties;
    }

    private sealed class ValueDescriptor : PropertyDescriptor
    {
        public ValueDescriptor() : base("Value", null) { }

        public override Type ComponentType => typeof(PropertyBag);
        public override Type PropertyType => typeof(int);
        public override bool IsReadOnly => true;
        public override object GetValue(object? component) => 5;
        public override bool CanResetValue(object component) => false;
        public override bool ShouldSerializeValue(object component) => false;
        public override void ResetValue(object component) => throw new NotSupportedException();
        public override void SetValue(object? component, object? value) => throw new NotSupportedException();
    }
}
