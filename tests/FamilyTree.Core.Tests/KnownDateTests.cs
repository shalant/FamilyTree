using FamilyTree.Shared.Dates;
using FamilyTree.Shared.Enums;
using FluentAssertions;
using Xunit;

namespace FamilyTree.Core.Tests;

public class KnownDateTests
{
    [Theory]
    [InlineData("1920", "1920", DatePrecision.Year)]
    [InlineData(" about 1920 ", "about 1920", DatePrecision.AboutYear)]
    [InlineData("About 1920", "about 1920", DatePrecision.AboutYear)]
    [InlineData("c. 1920", "about 1920", DatePrecision.AboutYear)]
    [InlineData("c1920", "about 1920", DatePrecision.AboutYear)]
    [InlineData("ca 1920", "about 1920", DatePrecision.AboutYear)]
    [InlineData("circa 1920", "about 1920", DatePrecision.AboutYear)]
    [InlineData("~1920", "about 1920", DatePrecision.AboutYear)]
    [InlineData("March 1920", "Mar 1920", DatePrecision.Month)]
    [InlineData("sept 1920", "Sep 1920", DatePrecision.Month)]
    [InlineData("3/1920", "Mar 1920", DatePrecision.Month)]
    [InlineData("April 1920", "Apr 1920", DatePrecision.Month)]
    [InlineData("March 4, 1920", "4 Mar 1920", DatePrecision.Day)]
    [InlineData("Mar. 4th 1920", "4 Mar 1920", DatePrecision.Day)]
    [InlineData("4 March 1920", "4 Mar 1920", DatePrecision.Day)]
    [InlineData("4th of March 1920", "4 Mar 1920", DatePrecision.Day)]
    [InlineData("3/4/1920", "4 Mar 1920", DatePrecision.Day)]
    [InlineData("03-04-1920", "4 Mar 1920", DatePrecision.Day)]
    [InlineData("25/3/1920", "25 Mar 1920", DatePrecision.Day)]
    [InlineData("1920-03-04", "4 Mar 1920", DatePrecision.Day)]
    [InlineData("1/1/1948", "1 Jan 1948", DatePrecision.Day)]
    [InlineData("February 29, 2000", "29 Feb 2000", DatePrecision.Day)]
    public void ReadsWhatPeopleType(string typed, string shown, DatePrecision precision)
    {
        KnownDate.TryParse(typed, out var d, out var error).Should().BeTrue(error);
        d!.Value.ToString().Should().Be(shown);
        d.Value.Precision.Should().Be(precision);
    }

    [Theory]
    [InlineData("the 20s", "decade")]
    [InlineData("1920s", "decade")]
    [InlineData("3/4/20", "year in full")]
    [InlineData("March '20", "year in full")]
    [InlineData("about March 1920", "year alone")]
    [InlineData("Feb 30 1920", "no February 30")]
    [InlineData("13/1920", "no month 13")]
    [InlineData("March 0 1920", "no March 0")]
    [InlineData("13/13/1920", "no month 13")]
    [InlineData("ma 1920", "Try")]
    [InlineData("cat 1920", "Try")]
    [InlineData("before the war", "Try")]
    [InlineData("about", "Try")]
    public void RefusesWithAHint_RatherThanGuessing(string typed, string hint)
    {
        KnownDate.TryParse(typed, out var d, out var error).Should().BeFalse();
        d.Should().BeNull();
        error.Should().Contain(hint);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void BlankMeansNoDate(string? typed)
    {
        KnownDate.TryParse(typed, out var d, out _).Should().BeTrue();
        d.Should().BeNull();
    }

    [Theory]
    [InlineData(DatePrecision.Day)]
    [InlineData(DatePrecision.Month)]
    [InlineData(DatePrecision.Year)]
    [InlineData(DatePrecision.AboutYear)]
    public void WhatTheBoxShows_ReadsBackTheSame(DatePrecision p)
    {
        for (var m = 1; m <= 12; m++)
        {
            var d = new KnownDate(new DateOnly(1920, m, 1), p);
            KnownDate.TryParse(d.ToInput(), out var back, out _).Should().BeTrue();
            back.Should().Be(d);
        }
    }

    [Fact]
    public void OlderDates_ReadFirstOfJanuaryAsTheYear_AndAnythingElseAsTheDay()
    {
        new KnownDate(new(1948, 1, 1), DatePrecision.Unspecified).ToString().Should().Be("1948");
        new KnownDate(new(1948, 1, 2), DatePrecision.Unspecified).ToString().Should().Be("2 Jan 1948");
        new KnownDate(new(1948, 1, 1), DatePrecision.Day).ToString().Should().Be("1 Jan 1948");
    }

    [Fact]
    public void UnknownParts_AreNeverKept()
    {
        new KnownDate(new(1948, 6, 9), DatePrecision.Year).Date.Should().Be(new DateOnly(1948, 1, 1));
        new KnownDate(new(1948, 6, 9), DatePrecision.Month).Date.Should().Be(new DateOnly(1948, 6, 1));
        new KnownDate(new(1948, 6, 9), (DatePrecision)99).Precision.Should().Be(DatePrecision.Unspecified);
    }
}
