module RoundTripTests

open System
open System.Collections.Generic
open Argon
open Xunit

let settings (handling: Nullable<TypeNameHandling>) =
    let settings = JsonSerializerSettings(TypeNameHandling = handling)
    settings.AddFSharpConverters()
    settings

let none = Nullable<TypeNameHandling>()

let write (value: 'T) handling = JsonConvert.SerializeObject(value, settings handling)

let read<'T> (json: string) handling = JsonConvert.DeserializeObject<'T>(json, settings handling)

let roundTrip (value: 'T) handling =
    let json = write value handling
    Assert.Equal<'T>(value, read<'T> json handling)
    json

[<Fact>]
let ``List with None`` () =
    let json = roundTrip [ Some 1; None ] none
    Assert.Equal("""[{"Case":"Some","Fields":[1]},null]""", json)

[<Fact>]
let ``List with null`` () =
    Assert.Equal("""["a",null]""", roundTrip [ "a"; null ] none)
    Assert.Equal("[1,null]", roundTrip [ Nullable 1; Nullable() ] none)

[<Fact>]
let ``List of values rejects null`` () =
    Assert.Throws<JsonSerializationException>(fun () -> read<int list> "[1,null]" none |> ignore)
    |> ignore

    Assert.Throws<JsonSerializationException>(fun () -> read<Guid list> "[null]" none |> ignore)
    |> ignore

[<Theory>]
[<InlineData(TypeNameHandling.Objects)>]
[<InlineData(TypeNameHandling.Arrays)>]
[<InlineData(TypeNameHandling.All)>]
[<InlineData(TypeNameHandling.Auto)>]
let ``Map with type names`` (handling: TypeNameHandling) =
    roundTrip (Map [ "b", 1; "a", 2 ]) (Nullable handling) |> ignore

[<Theory>]
[<InlineData(TypeNameHandling.Objects)>]
[<InlineData(TypeNameHandling.All)>]
[<InlineData(TypeNameHandling.Auto)>]
let ``Nested Map with type names`` (handling: TypeNameHandling) =
    roundTrip (Map [ 1, Map [ "a", [ 1; 2 ] ]; 2, Map.empty ]) (Nullable handling) |> ignore

type Animal(name: string) =
    member val Name = name with get, set

    override this.Equals(other) =
        match other with
        | :? Animal as animal -> animal.GetType() = this.GetType() && animal.Name = this.Name
        | _ -> false

    override this.GetHashCode() = this.Name.GetHashCode()

type Dog(name) =
    inherit Animal(name)

type Owner =
    | Owner of Animal
    | Shelter of animals: Animal list * label: obj

[<Theory>]
[<InlineData(TypeNameHandling.Objects)>]
[<InlineData(TypeNameHandling.All)>]
[<InlineData(TypeNameHandling.Auto)>]
let ``Derived types in a list`` (handling: TypeNameHandling) =
    roundTrip [ Animal "a"; Dog "b" ] (Nullable handling) |> ignore

[<Fact>]
let ``Auto writes a type name only for the derived type`` () =
    Assert.Equal(
        """[{"Name":"a"},{"$type":"RoundTripTests+Dog, Argon.FSharp.Tests","Name":"b"}]""",
        write [ Animal "a"; Dog "b" ] (Nullable TypeNameHandling.Auto)
    )

[<Theory>]
[<InlineData(TypeNameHandling.Objects)>]
[<InlineData(TypeNameHandling.All)>]
[<InlineData(TypeNameHandling.Auto)>]
let ``Derived types in union fields`` (handling: TypeNameHandling) =
    roundTrip
        [ Owner(Animal "a"); Owner(Dog "b"); Shelter([ Animal "c"; Dog "d" ], Dog "e") ]
        (Nullable handling)
    |> ignore

type Money =
    | USD of decimal
    | Split of decimal * Nullable<decimal> * Money option

let large = 1234567890123.4567m

[<Fact>]
let ``List of decimals`` () =
    Assert.Equal("[1234567890123.4567,79228162514264337593543950335.0]", roundTrip [ large; Decimal.MaxValue ] none)

[<Fact>]
let ``Union with decimals`` () =
    Assert.Equal("""{"Case":"USD","Fields":[1234567890123.4567]}""", roundTrip (USD large) none)
    roundTrip (USD Decimal.MaxValue) none |> ignore
    roundTrip (Split(large, Nullable large, Some(USD large))) none |> ignore
    roundTrip (Split(large, Nullable(), None)) none |> ignore
    roundTrip [ Some large; None ] none |> ignore
    roundTrip (Map [ "a", Some large ]) none |> ignore

type Tree =
    | Leaf of int
    | Node of Tree * Tree
    | Empty

type Everything =
    | Everything of
        int: int *
        int64: int64 *
        float: float *
        float32: float32 *
        text: string *
        flag: bool *
        date: DateTime *
        offset: DateTimeOffset *
        guid: Guid *
        bytes: byte[] *
        list: int list *
        map: Map<string, Tree> *
        tree: Tree

let everything =
    Everything(
        1,
        Int64.MaxValue,
        1.5,
        2.5f,
        "2020-01-02T03:04:05",
        true,
        DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc),
        DateTimeOffset(2020, 1, 2, 3, 4, 5, TimeSpan.FromHours 2.),
        Guid("f0f5c0a4-6f0c-4c0b-9a59-2e6b1ac0a7a1"),
        [| 1uy; 2uy |],
        [ 1; 2 ],
        Map [ "a", Leaf 1 ],
        Node(Leaf 1, Node(Empty, Leaf 2))
    )

[<Theory>]
[<InlineData(TypeNameHandling.None)>]
[<InlineData(TypeNameHandling.All)>]
[<InlineData(TypeNameHandling.Auto)>]
let ``Union with every kind of field`` (handling: TypeNameHandling) =
    roundTrip everything (Nullable handling) |> ignore

type Bytes =
    | Memory of ReadOnlyMemory<byte>
    | Array of byte[]

// written as base64, and an array of numbers can be read too
[<Fact>]
let ``Byte fields`` () =
    let toArray bytes =
        match bytes with
        | Memory memory -> memory.ToArray()
        | Array array -> array

    let data = [| 1uy; 2uy |]
    let json = write [ Memory(ReadOnlyMemory data); Array data ] none
    Assert.Equal("""[{"Case":"Memory","Fields":["AQI="]},{"Case":"Array","Fields":["AQI="]}]""", json)

    for json in [ json; """[{"Case":"Memory","Fields":[[1,2]]},{"Case":"Array","Fields":[[1,2]]}]""" ] do
        for bytes in read<Bytes list> json none do
            Assert.Equal<byte[]>(data, toArray bytes)

    Assert.Equal<byte[]>(data, (read<ReadOnlyMemory<byte> list> """["AQI="]""" none).Head.ToArray())

// the case is needed to know the types of the fields, so fields that come first are held until then
[<Fact>]
let ``Union with fields before the case`` () =
    Assert.Equal(Node(Leaf 1, Empty), read """{"Fields":[{"Fields":[1],"Case":"Leaf"},{"Case":"Empty"}],"Case":"Node"}""" none)

[<Theory>]
[<InlineData("""{"Case":"Node","Fields":[{"Case":"Empty"}]}""")>]
[<InlineData("""{"Case":"Leaf","Fields":[1,2]}""")>]
[<InlineData("""{"Case":"Leaf","Fields":[1,{"a":[2]},[3]]}""")>]
[<InlineData("""{"Case":"Leaf","Fields":[]}""")>]
[<InlineData("""{"Fields":[1,2],"Case":"Leaf"}""")>]
let ``Union with the wrong number of fields`` (json: string) =
    let exception' =
        Assert.Throws<JsonSerializationException>(fun () -> read<Tree> json none |> ignore)

    Assert.StartsWith("The number of field values does not match the number of properties", exception'.Message)

[<Theory>]
[<InlineData("""{"Case":"Leaf","Fields":[""")>]
[<InlineData("""{"Case":"Leaf","Fields":[1""")>]
[<InlineData("""{"Case":"Leaf","Fields":[1]""")>]
[<InlineData("""{"Case":"Leaf","Fields":[1,""")>]
[<InlineData("""{"Case":"Node","Fields":[{"Case":"Leaf","Fields":[1""")>]
let ``Truncated union throws`` (json: string) =
    Assert.ThrowsAny<JsonException>(fun () -> read<Tree> json none |> ignore) |> ignore

type Release = Release of Version

let readHandlingErrors<'T> (json: string) =
    let settings = settings none
    let errors = List<string>()

    settings.DeserializeError <-
        OnDeserializeError(fun _ _ path _ _ markAsHandled ->
            errors.Add path
            markAsHandled.Invoke())

    JsonConvert.DeserializeObject<'T>(json, settings), List.ofSeq errors

// the reader carries on from the end of the value that had the error
[<Fact>]
let ``Handled error in a union field`` () =
    let result, errors =
        readHandlingErrors<Release list>
            """[{"Case":"Release","Fields":[{"a":{"b":[1,2]}}]},{"Case":"Release","Fields":["3.0"]}]"""

    Assert.Equal<Release list>([ Release null; Release(Version(3, 0)) ], result)
    Assert.Equal<string list>([ "[0].Fields[0]" ], errors)

[<Fact>]
let ``Handled error in a list item`` () =
    let result, errors = readHandlingErrors<Version list> """[{"a":{"b":[1,2]}},"3.0"]"""
    Assert.Equal<Version list>([ null; Version(3, 0) ], result)
    Assert.Equal<string list>([ "[0]" ], errors)

// a union can not be made without its field, so it is left out as any other invalid item is
[<Fact>]
let ``Handled error in a union field of a value type`` () =
    let result, errors =
        readHandlingErrors<List<Tree>> """[{"Case":"Leaf","Fields":["a"]},{"Case":"Leaf","Fields":[3]}]"""

    Assert.Equal<Tree>([ Leaf 3 ], result)
    Assert.Equal<string list>([ "[0].Fields[0]" ], errors)
