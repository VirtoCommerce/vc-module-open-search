using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using AutoFixture;
using FluentAssertions;
using Moq;
using OpenSearch.Client;
using OpenSearch.Net;
using VirtoCommerce.OpenSearch.Data;
using VirtoCommerce.SearchModule.Core.Model;
using Xunit;
using SearchRequest = VirtoCommerce.SearchModule.Core.Model.SearchRequest;

namespace VirtoCommerce.OpenSearch.Tests
{
    [Trait("Category", "Unit")]
    public class OpenSearchRequestBuilderTests
    {
        private readonly OpenSearchRequestBuilderTestProxy _testClass = new();
        private readonly Fixture _fixture = new();

        [Theory]
        [InlineData("0", "false")]
        [InlineData("1", "true")]
        [InlineData("true", "true")]
        [InlineData("false", "false")]
        [InlineData("tRuE", "true")]
        [InlineData("FaLsE", "false")]
        public void CreateTermFilter_BooleanAggregate_ShouldCreateCorrectValues(string value, string convertedValue)
        {
            // Arrange
            var fieldName = _fixture.Create<string>();

            var termFilter = new TermFilter
            {
                Values = new[] { value },
                FieldName = fieldName
            };

            var booleanPropertyMock = new Mock<IProperty>();
            booleanPropertyMock
                .SetupGet(x => x.Type)
                .Returns("boolean");

            var availableFields = new Properties<IProperties>(new Dictionary<PropertyName, IProperty>
            {
                { fieldName, booleanPropertyMock.Object }
            });

            // Act
            var result = _testClass.CreateTermFilterProxy(termFilter, availableFields) as IQueryContainer;

            // Assert
            result.Terms.Terms.Should().Contain(convertedValue);
        }

        [Theory]
        [InlineData(new string[] { null }, new string[0])]
        [InlineData(new[] { null, "a" }, new[] { "a" })]
        public void CreateTermFilter_NullValues_ShouldBeDropped(string[] filterValues, string[] expectedValues)
        {
            // Arrange
            var fieldName = _fixture.Create<string>();

            var termFilter = new TermFilter
            {
                Values = filterValues,
                FieldName = fieldName
            };

            // Act
            using var result = BuildRequestBody(new SearchRequest { Filter = termFilter });

            // Assert
            // A missing "post_filter" means "no filter" and returns every record.
            var values = result.RootElement.GetProperty("post_filter").GetProperty("terms").GetProperty(fieldName);
            values.EnumerateArray().Select(x => x.GetString()).Should().Equal(expectedValues);
            termFilter.Values.Should().Equal(filterValues);
        }

        [Fact]
        public void CreateIdsFilter_OnlyNullValues_ShouldMatchNothing()
        {
            // Arrange
            var idsFilter = new IdsFilter
            {
                Values = new string[] { null }
            };

            // Act
            using var result = BuildRequestBody(new SearchRequest { Filter = idsFilter });

            // Assert
            var values = result.RootElement.GetProperty("post_filter").GetProperty("ids").GetProperty("values");
            values.EnumerateArray().Should().BeEmpty();
            idsFilter.Values.Should().Equal(new string[] { null });
        }

        [Fact]
        public void CreateTermFilter_EmptyString_ShouldBeSent()
        {
            // Arrange
            var fieldName = _fixture.Create<string>();

            var termFilter = new TermFilter
            {
                Values = new[] { "" },
                FieldName = fieldName
            };

            // Act
            using var result = BuildRequestBody(new SearchRequest { Filter = termFilter });

            // Assert
            var values = result.RootElement.GetProperty("post_filter").GetProperty("terms").GetProperty(fieldName);
            values.EnumerateArray().Select(x => x.GetString()).Should().Equal("");
        }

        [Fact]
        public void GetFilters_EmptyValues_ShouldBeIgnored()
        {
            // Arrange
            var termFilter = new TermFilter
            {
                Values = Array.Empty<string>(),
                FieldName = _fixture.Create<string>()
            };
            var idsFilter = new IdsFilter
            {
                Values = Array.Empty<string>()
            };

            // Act
            using var termResult = BuildRequestBody(new SearchRequest { Filter = termFilter });
            using var idsResult = BuildRequestBody(new SearchRequest { Filter = idsFilter });

            // Assert
            termResult.RootElement.TryGetProperty("post_filter", out _).Should().BeFalse();
            idsResult.RootElement.TryGetProperty("post_filter", out _).Should().BeFalse();
        }

        [Fact]
        public void TermAggregation_NullValues_ShouldBeDropped()
        {
            // Arrange
            var aggregation = new TermAggregationRequest
            {
                Id = "color",
                FieldName = "color",
                Values = new[] { null, "a" }
            };

            // Act
            using var result = BuildRequestBody(new SearchRequest { Aggregations = new List<AggregationRequest> { aggregation } });

            // Assert
            var include = result.RootElement.GetProperty("aggs").GetProperty("color").GetProperty("terms").GetProperty("include");
            include.EnumerateArray().Select(x => x.GetString()).Should().Equal("a");
        }

        [Fact]
        public void TermAggregation_OnlyNullValues_ShouldBeSkipped()
        {
            // Arrange
            var aggregation = new TermAggregationRequest
            {
                Id = "color",
                FieldName = "color",
                Values = new string[] { null }
            };

            // Act
            using var result = BuildRequestBody(new SearchRequest { Aggregations = new List<AggregationRequest> { aggregation } });

            // Assert
            // On a numeric, date or boolean field an empty "include" returns every bucket.
            result.RootElement.TryGetProperty("aggs", out _).Should().BeFalse();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void CreateRangeFilter_NoBounds_ShouldBeSent(string bound)
        {
            // Arrange
            var fieldName = _fixture.Create<string>();

            var rangeFilter = new RangeFilter
            {
                Values = new[] { new RangeFilterValue { Lower = bound, Upper = bound } },
                FieldName = fieldName
            };

            // Act
            using var result = BuildRequestBody(new SearchRequest { Filter = rangeFilter });

            // Assert
            var range = result.RootElement.GetProperty("post_filter").GetProperty("range").GetProperty(fieldName);
            range.EnumerateObject().Should().BeEmpty();
        }

        [Fact]
        public void CreateWildcardTermFilter_EmptyValue_ShouldBeSent()
        {
            // Arrange
            var fieldName = _fixture.Create<string>();

            var wildcardFilter = new WildCardTermFilter
            {
                Value = "",
                FieldName = fieldName
            };

            // Act
            using var result = BuildRequestBody(new SearchRequest { Filter = wildcardFilter });

            // Assert
            var wildcard = result.RootElement.GetProperty("post_filter").GetProperty("wildcard").GetProperty(fieldName);
            wildcard.GetProperty("value").GetString().Should().Be("");
        }

        private JsonDocument BuildRequestBody(SearchRequest request)
        {
            var searchRequest = _testClass.BuildRequest(request, "index", new Properties<IProperties>());

            return JsonDocument.Parse(new OpenSearchClient().RequestResponseSerializer.SerializeToString(searchRequest));
        }
    }

    public class OpenSearchRequestBuilderTestProxy : OpenSearchRequestBuilder
    {
        public QueryContainer CreateTermFilterProxy(TermFilter termFilter, Properties<IProperties> availableFields)
        {
            return base.CreateTermFilter(termFilter, availableFields);
        }
    }
}
