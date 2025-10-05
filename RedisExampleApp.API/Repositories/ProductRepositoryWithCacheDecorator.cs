using RedisExampleApp.API.Models;
using RedisExampleApp.Cache;
using StackExchange.Redis;
using System.Text.Json;

namespace RedisExampleApp.API.Repositories
{
    public class ProductRepositoryWithCacheDecorator : IProductRepository
    {
        private const string ProductCacheKey = "product_caches";
        private readonly IProductRepository _productRepository;
        private readonly RedisService _redisService;
        private readonly IDatabase _cacheRepository;

        public ProductRepositoryWithCacheDecorator(IProductRepository productRepository, RedisService redisService)
        {
            _productRepository = productRepository;
            _redisService = redisService;
            _cacheRepository = _redisService.GetDb(0);
        }

        public async Task<Product> AddProductAsync(Product product)
        {
            var newProduct = await _productRepository.AddProductAsync(product);

            if (await _cacheRepository.KeyExistsAsync(ProductCacheKey))
                await _cacheRepository.HashSetAsync(ProductCacheKey, product.Id, JsonSerializer.Serialize(product));
            return newProduct;
        }

        public async Task<List<Product>> GetAllProductsAsync()
        {
            if (!await _cacheRepository.KeyExistsAsync(ProductCacheKey))
            {
                return await LoadToCacheFromDbAsync();
            }
            var products = new List<Product>();
            var cacheProducts = await _cacheRepository.HashGetAllAsync(ProductCacheKey);
            foreach (var item in cacheProducts.ToList())
            {
                var product = JsonSerializer.Deserialize<Product>(item.Value);
                products.Add(product);
            }
            return products;
        }
        public async Task<Product> GetProductByIdAsync(int id)
        {
            if (await _cacheRepository.KeyExistsAsync(ProductCacheKey))
            {
                var product = await _cacheRepository.HashGetAsync(ProductCacheKey, id);
                return product.HasValue ? JsonSerializer.Deserialize<Product>(product) : null;
            }

            var products = await LoadToCacheFromDbAsync();
            return products.FirstOrDefault(p => p.Id == id);

        }
        private async Task<List<Product>> LoadToCacheFromDbAsync()
        {
            var products = await _productRepository.GetAllProductsAsync();
            foreach (var item in products)
            {
                await _cacheRepository.HashSetAsync(ProductCacheKey, item.Id, JsonSerializer.Serialize(item));
            }
            return products;
        }
    }
}
