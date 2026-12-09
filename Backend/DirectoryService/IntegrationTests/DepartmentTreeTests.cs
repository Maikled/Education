using Contracts.DTOs;
using Contracts.Errors.Enums;
using System.Net;

namespace IntegrationTests
{
    [Collection(IntegrationTestsCollection.Name)]
    public class DepartmentTreeTests : ApiTestsBase
    {
        public DepartmentTreeTests(TestsFactory testsFactory) : base(testsFactory)
        {

        }

        #region Tree (roots)

        [Fact]
        public async Task GetTree_with_empty_database_should_return_empty_array()
        {
            var roots = AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>("/departments/tree"));

            Assert.Empty(roots);
        }

        [Fact]
        public async Task GetTree_should_return_only_roots_with_children_flags()
        {
            var headId = await CreateDepartmentAsync("Head Office", "head");
            var salesId = await CreateDepartmentAsync("Sales", "sales", headId);
            await CreateDepartmentAsync("Retail", "retail", salesId);
            await CreateDepartmentAsync("Marketing", "marketing", headId);
            var accountingId = await CreateDepartmentAsync("Accounting", "accounting");

            var roots = AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>("/departments/tree"));

            Assert.Collection(
                roots,
                accounting =>
                {
                    Assert.Equal(accountingId, accounting.Id);
                    Assert.Equal(0, accounting.Depth);
                    Assert.Null(accounting.ParentId);
                    Assert.False(accounting.HasChildren);
                    Assert.Equal(0, accounting.ChildrenCount);
                },
                head =>
                {
                    Assert.Equal(headId, head.Id);
                    Assert.Equal("head", head.Path);
                    Assert.Equal(0, head.Depth);
                    Assert.True(head.HasChildren);
                    Assert.Equal(2, head.ChildrenCount);
                });
        }

        [Fact]
        public async Task GetTree_should_hide_soft_deleted_roots()
        {
            var deletedId = await CreateDepartmentAsync("Archive", "archive");
            var aliveId = await CreateDepartmentAsync("Sales", "sales");
            AssertSuccess(await DeleteAsync<object>($"/departments/{deletedId}"));

            var roots = AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>("/departments/tree"));

            Assert.Equal(aliveId, Assert.Single(roots).Id);
        }

        #endregion

        #region Children

        [Fact]
        public async Task GetChildren_should_return_only_direct_children()
        {
            var headId = await CreateDepartmentAsync("Head Office", "head");
            var salesId = await CreateDepartmentAsync("Sales", "sales", headId);
            await CreateDepartmentAsync("Retail", "retail", salesId);
            var marketingId = await CreateDepartmentAsync("Marketing", "marketing", headId);

            var children = AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{headId}/children"));

            Assert.Collection(
                children,
                marketing =>
                {
                    Assert.Equal(marketingId, marketing.Id);
                    Assert.Equal("head.marketing", marketing.Path);
                    Assert.Equal(1, marketing.Depth);
                    Assert.Equal(headId, marketing.ParentId);
                    Assert.False(marketing.HasChildren);
                },
                sales =>
                {
                    Assert.Equal(salesId, sales.Id);
                    Assert.Equal(1, sales.Depth);
                    Assert.True(sales.HasChildren);
                    Assert.Equal(1, sales.ChildrenCount);
                });
        }

        [Fact]
        public async Task GetChildren_of_leaf_should_return_empty_array()
        {
            var leafId = await CreateDepartmentAsync("Sales", "sales");

            var children = AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{leafId}/children"));

            Assert.Empty(children);
        }

        [Fact]
        public async Task GetChildren_with_not_existing_id_should_return_not_found()
        {
            var response = await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{Guid.NewGuid()}/children");

            AssertError(response, HttpStatusCode.NotFound, AppErrorType.NotFound, "department");
        }

        [Fact]
        public async Task GetChildren_should_hide_soft_deleted_children()
        {
            var headId = await CreateDepartmentAsync("Head Office", "head");
            var deletedId = await CreateDepartmentAsync("Archive", "archive", headId);
            var aliveId = await CreateDepartmentAsync("Sales", "sales", headId);
            AssertSuccess(await DeleteAsync<object>($"/departments/{deletedId}"));

            var children = AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{headId}/children"));

            Assert.Equal(aliveId, Assert.Single(children).Id);

            var head = Assert.Single(AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>("/departments/tree")));
            Assert.Equal(1, head.ChildrenCount);
        }

        [Fact]
        public async Task GetChildren_of_soft_deleted_department_should_return_not_found()
        {
            var departmentId = await CreateDepartmentAsync("Archive", "archive");
            AssertSuccess(await DeleteAsync<object>($"/departments/{departmentId}"));

            var response = await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{departmentId}/children");

            AssertError(response, HttpStatusCode.NotFound, AppErrorType.NotFound, "department");
        }

        #endregion

        #region Ancestors

        [Fact]
        public async Task GetAncestors_should_return_chain_from_root_to_parent()
        {
            var headId = await CreateDepartmentAsync("Head Office", "head");
            var salesId = await CreateDepartmentAsync("Sales", "sales", headId);
            var retailId = await CreateDepartmentAsync("Retail", "retail", salesId);
            var storesId = await CreateDepartmentAsync("Stores", "stores", retailId);

            var ancestors = AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{storesId}/ancestors"));

            Assert.Equal([headId, salesId, retailId], ancestors.Select(a => a.Id));
            Assert.Equal([0, 1, 2], ancestors.Select(a => a.Depth));
            Assert.All(ancestors, a => Assert.True(a.HasChildren));
        }

        [Fact]
        public async Task GetAncestors_of_root_should_return_empty_array()
        {
            var rootId = await CreateDepartmentAsync("Head Office", "head");

            var ancestors = AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{rootId}/ancestors"));

            Assert.Empty(ancestors);
        }

        [Fact]
        public async Task GetAncestors_with_not_existing_id_should_return_not_found()
        {
            var response = await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{Guid.NewGuid()}/ancestors");

            AssertError(response, HttpStatusCode.NotFound, AppErrorType.NotFound, "department");
        }

        #endregion

        #region Search

        [Fact]
        public async Task Search_should_return_matches_with_ancestors_case_insensitive()
        {
            var headId = await CreateDepartmentAsync("Head Office", "head");
            var salesId = await CreateDepartmentAsync("Sales", "sales", headId);
            var retailId = await CreateDepartmentAsync("Retail Sales", "retail", salesId);
            await CreateDepartmentAsync("Marketing", "marketing", headId);

            var results = AssertSuccess(await GetAsync<List<DepartmentSearchItemDto>>("/departments/tree/search?q=SALES"));

            Assert.Collection(
                results,
                retail =>
                {
                    Assert.Equal(retailId, retail.Department.Id);
                    Assert.Equal("head.sales.retail", retail.Department.Path);
                    Assert.Equal(2, retail.Department.Depth);
                    Assert.Equal([headId, salesId], retail.Ancestors.Select(a => a.Id));
                },
                sales =>
                {
                    Assert.Equal(salesId, sales.Department.Id);
                    Assert.True(sales.Department.HasChildren);
                    Assert.Equal([headId], sales.Ancestors.Select(a => a.Id));
                });
        }

        [Fact]
        public async Task Search_root_match_should_have_no_ancestors()
        {
            var headId = await CreateDepartmentAsync("Head Office", "head");

            var result = Assert.Single(AssertSuccess(await GetAsync<List<DepartmentSearchItemDto>>("/departments/tree/search?q=of")));

            Assert.Equal(headId, result.Department.Id);
            Assert.Empty(result.Ancestors);
        }

        [Fact]
        public async Task Search_without_matches_should_return_empty_array()
        {
            await CreateDepartmentAsync("Sales", "sales");

            var results = AssertSuccess(await GetAsync<List<DepartmentSearchItemDto>>("/departments/tree/search?q=zzz"));

            Assert.Empty(results);
        }

        [Fact]
        public async Task Search_should_treat_like_wildcards_literally()
        {
            await CreateDepartmentAsync("Sales", "sales");

            var results = AssertSuccess(await GetAsync<List<DepartmentSearchItemDto>>("/departments/tree/search?q=%25%25"));

            Assert.Empty(results);
        }

        [Fact]
        public async Task Search_should_hide_soft_deleted_departments()
        {
            var deletedId = await CreateDepartmentAsync("Sales Archive", "archive");
            var aliveId = await CreateDepartmentAsync("Sales", "sales");
            AssertSuccess(await DeleteAsync<object>($"/departments/{deletedId}"));

            var results = AssertSuccess(await GetAsync<List<DepartmentSearchItemDto>>("/departments/tree/search?q=sales"));

            Assert.Equal(aliveId, Assert.Single(results).Department.Id);
        }

        [Theory]
        [InlineData("?q=a")]
        [InlineData("?q=%20a%20")]
        [InlineData("?q=")]
        [InlineData("")]
        public async Task Search_with_too_short_query_should_return_bad_request(string queryString)
        {
            var response = await GetAsync<List<DepartmentSearchItemDto>>($"/departments/tree/search{queryString}");

            AssertError(response, HttpStatusCode.BadRequest, AppErrorType.Validation, "search");
        }

        #endregion

        #region Depth

        [Fact]
        public async Task UpdateDepartment_with_new_parent_should_recalculate_depth()
        {
            var headId = await CreateDepartmentAsync("Head Office", "head");
            var salesId = await CreateDepartmentAsync("Sales", "sales", headId);
            var retailId = await CreateDepartmentAsync("Retail", "retail");

            AssertSuccess(await PatchAsync<object>($"/departments/{retailId}", new UpdateDepartmentDto("Retail", "retail", salesId)));

            var retail = Assert.Single(AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{salesId}/children")));
            Assert.Equal(retailId, retail.Id);
            Assert.Equal("head.sales.retail", retail.Path);
            Assert.Equal(2, retail.Depth);
        }

        [Fact]
        public async Task UpdateDepartment_with_new_parent_should_move_whole_subtree()
        {
            var headId = await CreateDepartmentAsync("Head Office", "head");
            var salesId = await CreateDepartmentAsync("Sales", "sales");
            var retailId = await CreateDepartmentAsync("Retail", "retail", salesId);
            var storesId = await CreateDepartmentAsync("Stores", "stores", retailId);

            AssertSuccess(await PatchAsync<object>($"/departments/{salesId}", new UpdateDepartmentDto("Sales", "sales", headId)));

            var retail = Assert.Single(AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{salesId}/children")));
            Assert.Equal(retailId, retail.Id);
            Assert.Equal("head.sales.retail", retail.Path);
            Assert.Equal(2, retail.Depth);

            var stores = Assert.Single(AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{retailId}/children")));
            Assert.Equal(storesId, stores.Id);
            Assert.Equal("head.sales.retail.stores", stores.Path);
            Assert.Equal(3, stores.Depth);

            var ancestors = AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{storesId}/ancestors"));
            Assert.Equal([headId, salesId, retailId], ancestors.Select(a => a.Id));
        }

        [Fact]
        public async Task UpdateDepartment_to_root_should_move_whole_subtree_up()
        {
            var headId = await CreateDepartmentAsync("Head Office", "head");
            var salesId = await CreateDepartmentAsync("Sales", "sales", headId);
            var retailId = await CreateDepartmentAsync("Retail", "retail", salesId);

            AssertSuccess(await PatchAsync<object>($"/departments/{salesId}", new UpdateDepartmentDto("Sales", "sales", null)));

            var retail = Assert.Single(AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{salesId}/children")));
            Assert.Equal(retailId, retail.Id);
            Assert.Equal("sales.retail", retail.Path);
            Assert.Equal(1, retail.Depth);

            Assert.Empty(AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{headId}/children")));
        }

        [Fact]
        public async Task UpdateDepartment_slug_should_update_descendant_paths()
        {
            var headId = await CreateDepartmentAsync("Head Office", "head");
            var retailId = await CreateDepartmentAsync("Retail", "retail", headId);

            AssertSuccess(await PatchAsync<object>($"/departments/{headId}", new UpdateDepartmentDto("Head Office", "main", null)));

            var retail = Assert.Single(AssertSuccess(await GetAsync<List<DepartmentTreeItemDto>>($"/departments/{headId}/children")));
            Assert.Equal(retailId, retail.Id);
            Assert.Equal("main.retail", retail.Path);
            Assert.Equal(1, retail.Depth);
        }

        #endregion

        private async Task<Guid> CreateDepartmentAsync(string name, string slug, Guid? parentId = null)
        {
            var response = await PostAsync<Guid>("/departments/", new CreateDepartmentDto(name, slug, parentId, null));
            var id = AssertSuccess(response, HttpStatusCode.Created);
            Assert.NotEqual(Guid.Empty, id);

            return id;
        }
    }
}
