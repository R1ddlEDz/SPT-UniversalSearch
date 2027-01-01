using System.Collections;
using System.Reflection;
using Il2CppInterop.Runtime.InteropTypes;

namespace SPT.UniversalSearch;

// Read only the native recipe descriptors currently assigned to the production
// panel. No view visibility, eligibility, crafting or inventory calls.
internal static class RecipeScope
{
    private static MethodInfo? _schemes, _requirements, _productCast, _itemCast, _resourceCast,
        _productId, _itemId, _resourceId;
    private static bool _ready;
    private const BindingFlags Flags = BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;

    public static void Initialize(Type panel)
    {
        try
        {
            var assembly=panel.Assembly;
            var scheme=assembly.GetType("EFT.Hideout.BaseHideoutScheme",false);
            var product=assembly.GetType("EFT.Hideout.ProductionScheme",false);
            var item=assembly.GetType("EFT.Hideout.ItemRequirement",false);
            var resource=assembly.GetType("EFT.Hideout.ResourceRequirement",false);
            if(scheme==null || product==null || item==null || resource==null) return;
            _schemes=panel.GetMethod("get__schemes",Flags,null,Type.EmptyTypes,null);
            _requirements=scheme.GetMethod("get_requirements",Flags,null,Type.EmptyTypes,null);
            _productId=product.GetMethod("get_endProduct",Flags,null,Type.EmptyTypes,null);
            _itemId=item.GetMethod("get_TemplateId",Flags,null,Type.EmptyTypes,null);
            _resourceId=resource.GetMethod("get_TemplateId",Flags,null,Type.EmptyTypes,null);
            var tryCast=typeof(Il2CppObjectBase).GetMethods(Flags)
                .SingleOrDefault(m=>m.Name=="TryCast" && m.IsGenericMethodDefinition &&
                    m.GetGenericArguments().Length==1 && m.GetParameters().Length==0);
            if(tryCast==null || _schemes==null || _requirements==null || _productId?.ReturnType.FullName!="EFT.MongoID" ||
                _itemId?.ReturnType!=typeof(string) || _resourceId?.ReturnType!=typeof(string)) return;
            _productCast=tryCast.MakeGenericMethod(product);
            _itemCast=tryCast.MakeGenericMethod(item);
            _resourceCast=tryCast.MakeGenericMethod(resource);
            _ready=true;
        }
        catch { _ready=false; }
    }

    public static IReadOnlySet<string>? TryRead(object panel)
    {
        if(!_ready) return null;
        try
        {
            var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var schemes=_schemes!.Invoke(panel,null) as IEnumerable;
            if(schemes==null) return null;
            int count=0;
            foreach(var scheme in schemes)
            {
                if(++count>1000 || scheme==null) return null;
                // ProductionScheme is a subclass of BaseHideoutScheme; interop
                // wrappers may be typed as the base, so use native TryCast.
                var product=_productCast!.Invoke(scheme,null);
                if(product==null) continue;
                var end=_productId!.Invoke(product,null)?.ToString();
                if(!AddId(ids,end)) return null;
                var rawRequirements=_requirements!.Invoke(scheme,null);
                if(rawRequirements==null) continue;
                if(rawRequirements is not IEnumerable requirements) return null;
                int requirementCount=0;
                foreach(var req in requirements)
                {
                    if(++requirementCount>1000) return null;
                    if(req==null) continue;
                    var item=_itemCast!.Invoke(req,null);
                    if(item!=null)
                    {
                        var value=_itemId!.Invoke(item,null) as string;
                        if(!AddId(ids,value)) return null;
                        continue;
                    }
                    var resource=_resourceCast!.Invoke(req,null);
                    if(resource!=null && !AddId(ids,_resourceId!.Invoke(resource,null) as string)) return null;
                }
            }
            return ids.Count>0 ? ids : null;
        }
        catch { return null; }
    }

    private static bool AddId(HashSet<string> ids,string? id)
    {
        if(id?.Length!=24 || !id.All(Uri.IsHexDigit)) return false;
        ids.Add(id);
        return true;
    }
}
