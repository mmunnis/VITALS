using System.Security.Cryptography;

namespace Vitals.Api.Users;

/// <summary>
/// The passwords VITALS makes for new accounts and resets (the admin screens spec, 3.7): three everyday words and a
/// number, such as <c>Tidal-ferry-cobalt-47</c>, easy to read out and type. Each part is chosen with a cryptographic
/// random number generator from 1,103 words and the numbers 10 to 99, about 37 bits in all: enough for a password
/// that is shown once and changed by its owner, behind the sign-in lockout. The first word starts with a capital and
/// the parts are joined by hyphens, so it keeps Identity's rules (a capital, a small letter, a digit, a symbol and at
/// least 12 characters).
/// </summary>
public static class PasswordGenerator
{
    private const string WordList = """
        abbey able acorn acre actor adapt adobe aerial agate agent agile alarm album alder algae alley alloy almond
        alpha alpine amber amble amigo ample anchor angel angle ankle annex antler anvil apple apron aqua arbor arcade
        arch arena argon armor aroma arrow artist aspen asset aster atlas atom attic audio aunt autumn avenue avocado
        awake award axis azure bacon badge bagel baker bakery ballad balloon balmy bamboo banjo banner barge bark barley
        barn barrel basil basin basket batch baton beach beacon beagle beam bean bear beaver beetle bell belt bench
        berry bingo birch biscuit bison bistro blade blanket blaze blend blender blimp blink bloom blossom blue bluff
        board boat bobcat bolt bonfire bongo bonnet bonus booth border bottle boulder bounce bowl bracket branch brass
        brave bread breeze brick bridge brief brioche brisk broad bronze brook broom brush bubble bucket buckle budget
        buffalo bugle bulb bundle bunker bunny burner burrow bushel butter button buzz cabbage cabin cable cactus cadet
        cafe calm camel cameo camera camp canal candle candy canoe canopy canvas canyon cape caper caramel carbon cargo
        carpet carrot carton cascade cashew castle catalog cavern cedar celery cellar cello cement ceramic chalk chamber
        chapel chapter chariot charm cheddar cheese chef cherry chess chili chime chimney chip choir chord chorus
        chowder cider cinema circle citrus civic clam clamp clay clever cliff climb cloak clock closet clover coach
        coast cobalt cobble cocoa coconut coffee collar column comet comfy compass compost concert condor cookie copper
        coral corner cornet cottage cotton cougar cove cozy crane crate crater crayon creamy creek crest cricket crisp
        crocus crown cruise crumb crystal cube cupcake curling curtain cushion custard cycle cypress dahlia daisy dancer
        dapper dawn dazzle decade deck delta denim depot derby desert desk dessert dial diamond diary diner dingo dinner
        dock dolphin domain donkey doodle doorway dormant dove dozen dragon drawer dream drift drizzle drum duffel dune
        dusk dwell eager eagle earth easel easy echo eclipse edge elbow elder elegant ember emblem emerald enamel energy
        engine envoy epic equal errand estate evening event exact exhibit fable fabric fajita falcon fancy farm fawn
        feast feather fence fennel fern ferret ferry fiber fiddle field figure filbert finch firefly fjord flag flame
        flannel flask fleet flicker flint flock flora fluffy flute foam focus foggy folio fondue forest forge fortune
        fossil freckle fresh frigate frog frost fruit fudge funky funnel gadget galaxy galley gallon gallop garage
        garden garlic garnet garnish gate gazebo gazelle gecko gentle geyser giant ginger giraffe glacier glade glass
        glide glimmer globe glove glow goblet golden gondola goose gopher gorge gourd grain granite grape graph grassy
        gravel gravy green grill grotto grove guard guide guitar gull gumbo gusto gypsum habit halibut halo hamlet
        hammer hammock handle harbor harmony harp harvest hatch haven hawk hazel hazy heart hearth heather hedge helium
        helmet herald heron hickory hiker hill hilltop hinge hippo hobby holly honey hook hopper horizon hornet horse
        hotel hound hubcap humble hummus husky hymn icicle idea igloo index indigo inlet iris island ivory jackal jacket
        jade jaguar jasmine jaunty jelly jetty jewel jigsaw jingle jockey jogger jolly journal journey jubilee juice
        jumbo jungle juniper kale kayak keeper kelp kernel kettle kindle kingdom kiosk kite kitten kiwi knight knot
        koala label lace lacquer ladder ladle lagoon lake lamb lamp lantana lantern larch lark laser lasso latch latte
        lattice laurel lava lawn layer leaf ledge legend lemon lens lentil lettuce level lever library lichen lilac lily
        lime linden linen lingo lion lizard llama lobby locket lodge loft loom lotus lullaby lumber lunar lunch lynx
        lyric macaw magnet magpie mallard mammoth mango manor mantis maple marble margin marina market marmot marsh
        mascot mason meadow medal meerkat mellow melody melon mentor merit merry mesa mesh metal meteor midday midst
        mill mineral minnow mint mirror mitten moat mocha model modem mollusk monarch monsoon moose morning mortar
        mosaic moss motif motor mound muffin mural museum music mustang mustard nacho napkin narrow native nature nebula
        nectar needle nest nickel nimble noble nomad noodle north notch nougat nova novel nugget nursery nutmeg oasis
        oatmeal oboe ocean ocelot octave okra olive omega omelet onion onyx opal opera orange orbit orchard orchid organ
        origin osprey ostrich otter outback outpost oval oven oxygen oyster paddle pageant pagoda paisley palace palm
        pancake panda panel panther papaya paper parade parcel parka parrot parsley parsnip pasta pastel pastry patio
        patrol peach peak peanut pear pebble pebbly pecan pelican pencil penguin pennant peony pepper perch petal pewter
        piano pickle picnic pier pigeon pigment pillow pilot pine pioneer pixel plaid planet plank plateau platter plaza
        plover plum plume pocket poem polar poncho pond pony poplar poppy porch portal potato pottery pouch prairie
        praline pretzel prism propel pudding puffin pulse puma pumpkin puppet puzzle quail quaint quarry quartz quasar
        quest quiche quick quiet quill quilt quiver quota rabbit raccoon radar radiant radio radish raft railway rain
        rainbow raisin rally ramble ranch rapid rattan raven recipe redwood reef regal relay relic remedy rhubarb ribbon
        riddle ridge rind ripple river rivet roast robe robin rocket rocky rodeo roof rookie rose rotunda rover rowboat
        royal ruby rugby rumble rustic rustle sable saddle saffron saga salad salmon salsa salute sample sandal sandbar
        sardine satchel satin saucer sauna savanna scallop scarf scenic scholar scone scooter scout sculpt season sedan
        seed sentry sequoia serene shadow shelf shell shelter sherbet shore shovel shrimp sierra signal silver simple
        siren sketch skiff skillet skylark slate sled sleigh slipper slope smile snapper snorkel snow snowcap socket
        soda sofa solar sonnet sorbet sorrel soup spaniel spark sparkle sparrow spice spinach spiral sponge spoon spring
        sprout spruce square squash stable stadium stamp stanza star statue steam steel steeple stencil stitch stone
        stork storm story stove straw stream studio sturdy sugar summit sundial sunny supper surf sushi swallow swan
        sweater swift swirl symbol table tablet tackle taco taffy talon tandem tango tapir target tartan tassel tavern
        teal teapot temple tempo tender tennis tent terrace terrier thicket thimble thistle thunder thyme tiara ticket
        tide tiger timber tiny toast toffee token tomato tonic topaz topsoil torch toucan tower trail tram travel tread
        treaty trekker trellis trend trinket trolley trophy trout truffle trumpet tugboat tulip tuna tundra tunnel
        turnip turtle tutor tuxedo twig twine ukulele umber unicorn union unity upbeat upland urban useful utmost valley
        vanilla vapor vault velvet venture veranda verse vervain vessel vest village vine viola violet violin visor
        vista vivid vortex voyage wafer waffle wagon walkway walnut walrus wander warbler warmth wasabi water wattle
        wave weaver wedge whale wheat whisk whistle wicker widget willow window winter wisdom wizard wombat wonder woods
        woolen wreath wren yacht yarn yearly yellow yeoman yodel yogurt yonder zany zebra zenith zephyr zest zigzag zinc
        zipper zodiac zone
        """;

    /// <summary>The words parts are chosen from: four to seven small letters each, every one different.</summary>
    public static IReadOnlyList<string> Words { get; } = WordList.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    public static string Generate()
    {
        var first = Pick();
        return $"{char.ToUpperInvariant(first[0])}{first[1..]}-{Pick()}-{Pick()}-{RandomNumberGenerator.GetInt32(10, 100)}";
    }

    private static string Pick() => Words[RandomNumberGenerator.GetInt32(Words.Count)];
}
