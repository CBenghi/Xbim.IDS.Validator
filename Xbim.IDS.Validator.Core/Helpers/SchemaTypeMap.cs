using IdsLib.IfcSchema;
using System;
using System.Collections.Generic;
using System.Linq;
using Xbim.Common;
using Xbim.Common.Step21;
using Xbim.Ifc4.Interfaces;

namespace Xbim.IDS.Validator.Core.Helpers
{
    /// <summary>
    /// Provides mapping between IFC types across diffrent schemas where equivalents exist
    /// </summary>
    public class SchemaTypeMap
    {

        /// <summary>
        /// Infers the IFC2x3 equivalent of a new type in IFC 4, where one exists
        /// </summary>
        /// <remarks>Supports the implementation of the 'AirTerminal' issue in IFC2x3: https://github.com/buildingSMART/IDS/issues/116</remarks>
        /// <param name="model"></param>
        /// <param name="entityType"></param>
        /// <returns></returns>
        public static SchemaInference? InferSchemaForEntity(IModel model, string entityType)
        {
            if (_ifc2x3Inferences.TryGetValue(entityType, out var result))
            {
                return result;
            }
            return null;            
        }

        /// <summary>
        /// Given an IFC2x3 occurrence (e.g. <c>IfcFlowTerminal</c> typed by <c>IfcAirTerminalType</c>),
        /// returns the corresponding mapped IDS entity name in uppercase (e.g. <c>IFCAIRTERMINAL</c>), or <c>null</c> if none applies.
        /// </summary>
        public static string? InferIdsEntityForIfc2x3(IModel model, IPersistEntity entity)
        {
            if (model.SchemaVersion != XbimSchemaVersion.Ifc2X3 || entity is not IIfcObject obj)
            {
                return null;
            }

            var elementType = model.Metadata.ExpressType(entity)?.Name.ToUpperInvariant();
            if (elementType is null)
            {
                return null;
            }

            foreach (var rel in obj.IsTypedBy)
            {
                var definingType = rel.RelatingType != null
                    ? model.Metadata.ExpressType(rel.RelatingType)?.Name.ToUpperInvariant()
                    : null;
                if (definingType != null && _ifc2x3ReverseInferences.TryGetValue((elementType, definingType), out var idsEntity))
                {
                    return idsEntity;
                }
            }

            return null;
        }

        public static ClassInfo? GetSchemaEquivalent(IModel model, string entityType)
        {
            return model.SchemaVersion switch
            {
                Xbim.Common.Step21.XbimSchemaVersion.Ifc2X3 => GetEquivalent(_ifc2x3Equivalents, entityType),
                Xbim.Common.Step21.XbimSchemaVersion.Ifc4 => GetEquivalent(_ifc4Equivalents, entityType),
#if XbimV6
                Xbim.Common.Step21.XbimSchemaVersion.Ifc4x3 => GetEquivalent(_ifc4x3Equivalents, entityType),
#endif
                _ => null,
            };
        }

        private static ClassInfo? GetEquivalent(IDictionary<string, ClassInfo> schema, string entityType)
        {
            if(schema.ContainsKey(entityType))
            {
                return schema[entityType];
            }
            return null;
        }

        /// <summary>
        /// A map of IFC4 types to IFC2x3 equivalents using a qualifying DefiningType
        /// </summary>
        public static IEnumerable<KeyValuePair<string, SchemaInference>> Ifc2x3TypeMap { get => _ifc2x3Inferences; }

        private static readonly Lazy<IDictionary<string, SchemaInference>> lazySchemaMap = new Lazy<IDictionary<string, SchemaInference>>(BuildSchemaInferenceMappings);
        private static readonly Lazy<IDictionary<(string ElementUpper, string DefiningTypeUpper), string>> lazyReverseSchemaMap = new Lazy<IDictionary<(string ElementUpper, string DefiningTypeUpper), string>>(BuildReverseSchemaInferenceMappings);

        static IDictionary<string, SchemaInference> _ifc2x3Inferences => lazySchemaMap.Value;
        static IDictionary<(string ElementUpper, string DefiningTypeUpper), string> _ifc2x3ReverseInferences => lazyReverseSchemaMap.Value;

        // Inferences: New types in later schemas that can be inferred in IFC2x3 using Type information
        // Sourced directly from ids-lib's authoritative buildingSMART ifc2x3-occurrence-type-mapping-table.
        static IDictionary<string, SchemaInference> BuildSchemaInferenceMappings()
        {
            var dict = new Dictionary<string, SchemaInference>(StringComparer.OrdinalIgnoreCase);

            foreach (var mapping in SchemaInfo.Ifc2x3SpecialEntityMaps)
            {
                var elementInfo = SchemaInfo.SchemaIfc2x3[mapping.IfcEntity];
                var definingTypeInfo = SchemaInfo.SchemaIfc2x3[mapping.IfcEntityType];
                if (elementInfo != null && definingTypeInfo != null)
                {
                    dict[mapping.IdsEntity.ToUpperInvariant()] = new SchemaInference(elementInfo, definingTypeInfo);
                }
            }

            return dict;
        }

        static IDictionary<(string ElementUpper, string DefiningTypeUpper), string> BuildReverseSchemaInferenceMappings()
        {
            var dict = new Dictionary<(string ElementUpper, string DefiningTypeUpper), string>();

            foreach (var mapping in SchemaInfo.Ifc2x3SpecialEntityMaps)
            {
                dict[(mapping.IfcEntity.ToUpperInvariant(), mapping.IfcEntityType.ToUpperInvariant())] = mapping.IdsEntity.ToUpperInvariant();
            }

            return dict;
        }


        // Substitutions: where a type is deprecated / removed and there's a forwarding type we can use

        // types that don't yet exist in IFC2x3 but have a close equivalent
        static IDictionary<string, ClassInfo> _ifc2x3Equivalents = new Dictionary<string, ClassInfo>()

        {
            ["IFCDOORTYPE"] = SchemaInfo.SchemaIfc2x3["IfcDoorStyle"]!,
            ["IFCWINDOWTYPE"] = SchemaInfo.SchemaIfc2x3["IfcWindowStyle"]!,
            // Instances
            ["IFCBUILTELEMENT"] = SchemaInfo.SchemaIfc2x3["IfcBuildingElement"]!,

        };

        // types that don't exist (or no longer exist) in IFC4 but have a close equivalent 
        static IDictionary<string, ClassInfo> _ifc4Equivalents = new Dictionary<string, ClassInfo>()

        {
            ["IFCBUILTELEMENT"] = SchemaInfo.SchemaIfc4["IfcBuildingElement"]!,
            // TODO: IfcElectricalElement etc

        };

        // types that don't exist (or no longer exist) in IFC4x3 but have a close equivalent
        static IDictionary<string, ClassInfo> _ifc4x3Equivalents = new Dictionary<string, ClassInfo>()

        {
            ["IFCBUILDINGELEMENT"] = SchemaInfo.SchemaIfc4x3["IfcBuiltElement"]!,
            ["IFCDOORSTYLE"] = SchemaInfo.SchemaIfc4x3["IfcDoorType"]!,
            ["IFCWINDOWSTYLE"] = SchemaInfo.SchemaIfc4x3["IfcWindowType"]!,
            // TODO: 4x3 entities where there's a mapping
        };


    }

    /// <summary>
    /// Defines a combination of IfcElement and IfcType that can be used to infer an IFC4+ type in IFC2x3
    /// </summary>
    /// <remarks>e.g. IFC2x3's IFCAIRTERMINAL = IFCFlOWTERMINAL defined by an IFCAIRTERMINALTYPE</remarks>
    public class SchemaInference
    {

        internal SchemaInference(ClassInfo elementType, ClassInfo definingType)
        {
            DefiningType = definingType ?? throw new ArgumentNullException(nameof(definingType));
            ElementType = elementType ?? throw new ArgumentNullException(nameof(elementType));
        }
        /// <summary>
        /// The IfcTypeObject that defines the IFC2x3 element
        /// </summary>
        public ClassInfo DefiningType { get; private set; }

        /// <summary>
        /// The IfcProduct appropriate to the IFC2x3 element
        /// </summary>
        public ClassInfo ElementType { get; private set; }
    }
}
