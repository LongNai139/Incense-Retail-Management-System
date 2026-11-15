using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public interface ICategoryService
    {
        List<Category> ListCategories(int take = 0);
        Category? GetById(int id);
        (bool Success, string Message, int Id) Add(Category category);
        (bool Success, string Message) Update(Category category);
        (bool Success, string Message) Delete(int id);
        void InvalidateCache();
    }
}
