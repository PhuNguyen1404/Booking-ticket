namespace CinemaBooking.Infrastructure.Persistence.Seed;

// Facts (titles, years, running times, ratings, names) follow the IMDb Top 250 as of 2027-01-02.
// Taglines, synopses, themes, highlights and character descriptions are written for this project.
internal static class TopMovies
{
    public static IReadOnlyList<SeedMovie> All { get; } =
    [
        new(
            Title: "Nhà tù Shawshank",
            OriginalTitle: "The Shawshank Redemption",
            ReleaseYear: 1994,
            DurationMinutes: 142,
            AgeRating: "T18",
            Genre: "Drama",
            Director: "Frank Darabont",
            ImdbRating: 9.3m,
            Description: new(
                Tagline: "Sau những bức tường đá, hy vọng là thứ khó giam giữ nhất.",
                Synopsis:
                    "Andy Dufresne, một nhân viên ngân hàng trầm lặng, bị kết án chung thân về tội giết vợ và " +
                    "người tình của cô, dù anh một mực khẳng định mình vô tội. Anh bị đưa đến Shawshank, nhà tù " +
                    "nơi bạo lực và sự tùy tiện của cai ngục là chuyện thường ngày.\n\n" +
                    "Giữa những năm tháng dài, Andy kết thân với Red, người tù lâu năm có biệt tài kiếm được " +
                    "mọi thứ từ bên ngoài. Tài tính toán giúp anh được ban quản giáo để mắt tới, vừa được che " +
                    "chở vừa bị lợi dụng, còn anh vẫn lặng lẽ giữ cho mình một khoảng tự do mà không ai chạm " +
                    "tới được.",
                Themes: ["hy vọng", "tình bạn", "tự do", "công lý", "lòng kiên trì"],
                Highlights:
                [
                    "Tình bạn giữa Andy và Red lớn dần qua từng năm, giản dị mà sâu sắc.",
                    "Lời dẫn chuyện của Red đưa người xem đi qua nhiều thập niên một cách tự nhiên.",
                    "Tim Robbins và Morgan Freeman diễn tiết chế, càng xem càng thấm.",
                ]),
            Cast:
            [
                new(
                    "Tim Robbins",
                    "Andy Dufresne",
                    "Nhân viên ngân hàng ít lời, bị kết án chung thân. Anh đối mặt với nhà tù bằng sự bình tĩnh " +
                    "và kiên nhẫn hiếm có."),
                new(
                    "Morgan Freeman",
                    "Ellis \"Red\" Redding",
                    "Người tù lâu năm chuyên tuồn hàng vào trại. Từng trải và thực tế, Red không dễ tin vào hai " +
                    "chữ hy vọng."),
                new(
                    "Bob Gunton",
                    "Warden Samuel Norton",
                    "Giám đốc trại giam luôn nói về kỷ luật và đức tin. Sau vẻ đạo mạo là một con người đầy " +
                    "toan tính."),
                new(
                    "William Sadler",
                    "Heywood",
                    "Một tù nhân trong nhóm bạn của Red, hay đùa và nói thẳng. Anh góp tiếng cười giữa những " +
                    "ngày nặng nề."),
                new(
                    "Clancy Brown",
                    "Captain Byron Hadley",
                    "Đội trưởng cai ngục nổi tiếng tàn nhẫn. Chỉ cần ông ta xuất hiện là cả khu giam im bặt."),
                new(
                    "James Whitmore",
                    "Brooks Hatlen",
                    "Người tù già trông coi thư viện của trại. Ông đã sống sau song sắt gần trọn đời mình."),
            ]),
        new(
            Title: "Bố già",
            OriginalTitle: "The Godfather",
            ReleaseYear: 1972,
            DurationMinutes: 175,
            AgeRating: "T18",
            Genre: "Crime",
            Director: "Francis Ford Coppola",
            ImdbRating: 9.2m,
            Description: new(
                Tagline: "Gia đình là tất cả, và cái giá để bảo vệ nó chưa bao giờ rẻ.",
                Synopsis:
                    "Vito Corleone đứng đầu một gia tộc mafia đầy thế lực. Người ta tìm đến ông để xin công lý, " +
                    "xin che chở, và ông luôn giúp, với điều kiện một ngày nào đó ân tình ấy được đáp lại.\n\n" +
                    "Khi ông từ chối góp sức vào một mối làm ăn mới, thế cân bằng giữa các gia đình trong giới " +
                    "ngầm rạn vỡ. Michael, cậu con út vốn muốn đứng ngoài công việc của cha, dần bị cuốn vào " +
                    "cuộc đối đầu và phải chọn xem mình thực sự là ai.",
                Themes: ["gia đình", "quyền lực", "lòng trung thành", "tội ác"],
                Highlights:
                [
                    "Hành trình đổi thay của Michael được kể chậm rãi, từng bước đều thuyết phục.",
                    "Marlon Brando tạo nên một ông trùm nói khẽ mà ai cũng phải lắng nghe.",
                    "Những cảnh sum họp gia đình đặt cạnh bạo lực tạo sức ám ảnh khó quên.",
                ]),
            Cast:
            [
                new(
                    "Marlon Brando",
                    "Vito Corleone",
                    "Ông trùm của gia tộc Corleone, điềm đạm và sâu sắc. Với ông, lời hứa và gia đình đứng trên " +
                    "mọi thứ."),
                new(
                    "Al Pacino",
                    "Michael Corleone",
                    "Con út của Vito, một cựu quân nhân muốn sống đời lương thiện. Sự trầm tĩnh của anh che giấu " +
                    "một ý chí rất sắc."),
                new(
                    "James Caan",
                    "Sonny Corleone",
                    "Con trai cả, nóng nảy và bộc trực. Anh sẵn sàng lao vào chỗ nguy hiểm để bênh người thân."),
                new(
                    "Robert Duvall",
                    "Tom Hagen",
                    "Con nuôi và là cố vấn pháp lý của gia đình. Anh luôn giữ cái đầu lạnh khi những người khác " +
                    "mất bình tĩnh."),
                new(
                    "Diane Keaton",
                    "Kay Adams",
                    "Người yêu của Michael, lớn lên ngoài thế giới ngầm. Cô là tấm gương để thấy anh đã đổi khác " +
                    "ra sao."),
                new(
                    "John Cazale",
                    "Fredo Corleone",
                    "Người con trai thứ, hiền và yếu đuối hơn anh em mình. Anh khao khát được gia đình coi trọng."),
            ]),
        new(
            Title: "Kỵ sĩ bóng đêm",
            OriginalTitle: "The Dark Knight",
            ReleaseYear: 2008,
            DurationMinutes: 152,
            AgeRating: "T13",
            Genre: "Action",
            Director: "Christopher Nolan",
            ImdbRating: 9.1m,
            Description: new(
                Tagline: "Khi hỗn loạn gõ cửa Gotham, người hùng phải chọn mình sẽ trả giá đến đâu.",
                Synopsis:
                    "Gotham đang có cơ hội quét sạch tội phạm có tổ chức. Batman, trung úy James Gordon và công " +
                    "tố viên mới Harvey Dent cùng siết chặt vòng vây quanh các băng đảng, và lần đầu tiên người " +
                    "dân tin rằng thành phố có thể thay đổi.\n\n" +
                    "Rồi Joker xuất hiện, một kẻ không cần tiền cũng chẳng theo luật nào. Hắn đẩy thành phố vào " +
                    "những lựa chọn nghiệt ngã, buộc Bruce Wayne phải tự hỏi giới hạn của mình nằm ở đâu và liệu " +
                    "một người đeo mặt nạ có đủ sức giữ lại niềm tin cho Gotham.",
                Themes: ["hỗn loạn", "đạo đức", "hy sinh", "công lý"],
                Highlights:
                [
                    "Joker của Heath Ledger khó đoán đến mức mỗi lần xuất hiện đều căng thẳng.",
                    "Hành động dồn dập nhưng luôn gắn với những câu hỏi đạo đức rõ ràng.",
                    "Bộ ba Batman, Gordon và Dent tạo nên một câu chuyện tội phạm nhiều lớp.",
                ]),
            Cast:
            [
                new(
                    "Christian Bale",
                    "Bruce Wayne / Batman",
                    "Tỷ phú ban ngày, người canh giữ Gotham khi đêm xuống. Anh mong đến lúc thành phố không còn " +
                    "cần đến Batman."),
                new(
                    "Heath Ledger",
                    "Joker",
                    "Tên tội phạm mang gương mặt trang điểm nham nhở, thích gieo rắc hỗn loạn. Hắn muốn chứng " +
                    "minh ai cũng có thể gục ngã."),
                new(
                    "Aaron Eckhart",
                    "Harvey Dent",
                    "Công tố viên quả cảm, công khai đối đầu với các băng đảng. Nhiều người xem anh là niềm hy " +
                    "vọng mới của Gotham."),
                new(
                    "Michael Caine",
                    "Alfred Pennyworth",
                    "Quản gia trung thành của nhà Wayne. Ông là người khuyên nhủ thẳng thắn và ấm áp nhất bên " +
                    "cạnh Bruce."),
                new(
                    "Gary Oldman",
                    "James Gordon",
                    "Cảnh sát liêm chính hiếm hoi giữa một bộ máy nhiều kẻ tha hóa. Ông tin vào việc hợp tác " +
                    "với Batman."),
                new(
                    "Maggie Gyllenhaal",
                    "Rachel Dawes",
                    "Trợ lý công tố viên thông minh và bản lĩnh, bạn thuở nhỏ của Bruce. Cô đứng giữa hai người " +
                    "đàn ông cùng muốn cứu thành phố."),
            ]),
        new(
            Title: "Bố già phần II",
            OriginalTitle: "The Godfather Part II",
            ReleaseYear: 1974,
            DurationMinutes: 202,
            AgeRating: "T18",
            Genre: "Crime",
            Director: "Francis Ford Coppola",
            ImdbRating: 9.0m,
            Description: new(
                Tagline: "Một người cha dựng nên cơ nghiệp, một người con đánh đổi tất cả để giữ lấy nó.",
                Synopsis:
                    "Phim đan xen hai dòng thời gian. Ở một dòng, cậu bé Vito rời quê nhà Sicily sang Mỹ, lớn lên " +
                    "giữa khu phố nghèo của người nhập cư và từng bước tạo dựng chỗ đứng cho mình.\n\n" +
                    "Ở dòng còn lại, Michael Corleone đã là người đứng đầu gia tộc và muốn mở rộng công việc làm " +
                    "ăn sang những vùng đất mới. Một biến cố ngay trong nhà khiến anh nghi ngờ mọi người xung " +
                    "quanh, và càng nắm chặt quyền lực, anh càng xa dần những người thân yêu.",
                Themes: ["gia đình", "quyền lực", "nhập cư", "phản bội", "cô độc"],
                Highlights:
                [
                    "Hai câu chuyện cha và con soi chiếu nhau, càng xem càng thấy rõ khác biệt.",
                    "Robert De Niro khắc họa Vito thời trẻ bằng ánh mắt và sự im lặng đầy sức nặng.",
                    "Al Pacino cho thấy một Michael lạnh lùng, cô đơn ngay giữa đỉnh cao.",
                ]),
            Cast:
            [
                new(
                    "Al Pacino",
                    "Michael Corleone",
                    "Người đứng đầu gia tộc Corleone, tính toán kỹ và hiếm khi để lộ cảm xúc. Anh tin mình làm " +
                    "mọi thứ vì gia đình."),
                new(
                    "Robert De Niro",
                    "Vito Corleone (thời trẻ)",
                    "Chàng trai nhập cư chăm chỉ, kín tiếng và biết quan sát. Anh học cách giành lấy sự nể trọng " +
                    "của cả khu phố."),
                new(
                    "Robert Duvall",
                    "Tom Hagen",
                    "Người cố vấn lâu năm của gia đình. Anh trung thành, dù không phải lúc nào cũng được Michael " +
                    "cho biết hết."),
                new(
                    "Diane Keaton",
                    "Kay Corleone",
                    "Vợ của Michael, mong chồng giữ lời hứa đưa gia đình sang con đường hợp pháp. Sự kiên nhẫn " +
                    "của cô đang cạn dần."),
                new(
                    "John Cazale",
                    "Fredo Corleone",
                    "Người anh của Michael, dễ tổn thương và hay bị xem nhẹ. Anh muốn có một việc do chính mình " +
                    "làm chủ."),
                new(
                    "Lee Strasberg",
                    "Hyman Roth",
                    "Ông trùm già, đối tác làm ăn lão luyện của nhà Corleone. Vẻ ngoài ốm yếu của ông dễ khiến " +
                    "người ta mất cảnh giác."),
            ]),
        new(
            Title: "Chúa tể những chiếc nhẫn: Sự trở về của nhà vua",
            OriginalTitle: "The Lord of the Rings: The Return of the King",
            ReleaseYear: 2003,
            DurationMinutes: 201,
            AgeRating: "T13",
            Genre: "Adventure",
            Director: "Peter Jackson",
            ImdbRating: 9.0m,
            Description: new(
                Tagline: "Trận chiến cuối cùng cho Trung Địa được quyết định bởi cả gươm giáo lẫn lòng bền bỉ.",
                Synopsis:
                    "Đạo quân của Sauron dồn về Minas Tirith, thành trì lớn nhất còn lại của con người. Gandalf " +
                    "chạy đua với thời gian để tổ chức phòng thủ, trong khi Aragorn phải đối diện với dòng máu " +
                    "hoàng tộc mà bấy lâu anh còn ngần ngại gánh lấy.\n\n" +
                    "Cùng lúc ấy, Frodo và Sam lê bước vào Mordor, mang theo chiếc Nhẫn ngày một nặng. Gollum dẫn " +
                    "đường cho họ, nhưng trong lòng hắn đang tính toán một chuyện khác.",
                Themes: ["lòng dũng cảm", "tình bạn", "hy sinh", "vương quyền"],
                Highlights:
                [
                    "Cuộc vây hãm Minas Tirith có quy mô choáng ngợp, xứng đáng xem trên màn ảnh rộng.",
                    "Tình bạn của Frodo và Sam là trái tim ấm áp giữa khói lửa chiến tranh.",
                    "Nhiều tuyến truyện từ hai phần trước hội tụ trong một chương đầy cảm xúc.",
                ]),
            Cast:
            [
                new(
                    "Elijah Wood",
                    "Frodo Baggins",
                    "Chàng hobbit mang Nhẫn, đã kiệt sức sau chặng đường dài. Anh phải chống lại tiếng gọi của " +
                    "chính vật mình cần tiêu hủy."),
                new(
                    "Viggo Mortensen",
                    "Aragorn",
                    "Người lãng du mang dòng máu của các vị vua. Giờ là lúc anh đứng ra dẫn dắt loài người."),
                new(
                    "Ian McKellen",
                    "Gandalf",
                    "Vị pháp sư thông thái, chỗ dựa tinh thần của phe tự do. Ông giữ vững hàng ngũ khi nỗi sợ " +
                    "lan khắp thành."),
                new(
                    "Sean Astin",
                    "Samwise Gamgee",
                    "Người làm vườn trung hậu luôn ở cạnh Frodo. Sự lạc quan mộc mạc của Sam là điểm tựa cho " +
                    "cả hai."),
                new(
                    "Andy Serkis",
                    "Gollum",
                    "Sinh vật bị chiếc Nhẫn giày vò suốt nhiều thế kỷ. Hắn vừa dẫn đường vừa nuôi ý định giành " +
                    "lại báu vật."),
                new(
                    "Orlando Bloom",
                    "Legolas",
                    "Chàng tiên xạ thủ nhanh nhẹn và tinh mắt. Anh sát cánh cùng Aragorn trên những chặng đường " +
                    "nguy hiểm nhất."),
            ]),
        new(
            Title: "12 người đàn ông giận dữ",
            OriginalTitle: "12 Angry Men",
            ReleaseYear: 1957,
            DurationMinutes: 96,
            AgeRating: "P",
            Genre: "Drama",
            Director: "Sidney Lumet",
            ImdbRating: 9.0m,
            Description: new(
                Tagline: "Một căn phòng nóng bức, mười hai con người và một mạng sống đang chờ phán quyết.",
                Synopsis:
                    "Phiên tòa vừa kết thúc, mười hai bồi thẩm viên bước vào phòng nghị án để quyết định số phận " +
                    "một chàng trai trẻ bị buộc tội giết cha. Bằng chứng có vẻ đã rõ, và phần lớn mọi người chỉ " +
                    "muốn bỏ phiếu thật nhanh rồi ra về.\n\n" +
                    "Chỉ có bồi thẩm viên số 8 chưa sẵn lòng gật đầu. Ông đề nghị cả nhóm xem lại từng chi tiết, " +
                    "và cuộc thảo luận dần phơi bày định kiến, nỗi bực dọc cùng vết thương riêng của từng người.",
                Themes: ["công lý", "định kiến", "trách nhiệm", "tranh luận"],
                Highlights:
                [
                    "Gần như chỉ một căn phòng mà kịch tính không hề chùng xuống.",
                    "Mỗi bồi thẩm viên có cá tính riêng, được bộc lộ qua từng lời đối đáp.",
                    "Một bài học sáng rõ về việc dám đặt câu hỏi trước số đông.",
                ]),
            Cast:
            [
                new(
                    "Henry Fonda",
                    "Bồi thẩm viên số 8",
                    "Người đàn ông điềm tĩnh, không muốn quyết định một mạng người khi còn băn khoăn. Ông thuyết " +
                    "phục bằng lý lẽ hơn là lớn tiếng."),
                new(
                    "Lee J. Cobb",
                    "Bồi thẩm viên số 3",
                    "Người nóng tính và quả quyết nhất phòng. Sự gay gắt của ông dường như bắt nguồn từ chuyện " +
                    "riêng."),
                new(
                    "E.G. Marshall",
                    "Bồi thẩm viên số 4",
                    "Người lý trí, ăn nói chừng mực và bám sát chứng cứ. Ông là đối thủ tranh luận đáng gờm."),
                new(
                    "Jack Warden",
                    "Bồi thẩm viên số 7",
                    "Người hay đùa, chỉ mong xong việc để kịp đi xem bóng chày. Vụ án với ông chẳng mấy quan " +
                    "trọng."),
                new(
                    "Ed Begley",
                    "Bồi thẩm viên số 10",
                    "Người to tiếng, mang nặng thành kiến với tầng lớp của bị cáo. Lời lẽ của ông khiến không " +
                    "khí thêm ngột ngạt."),
                new(
                    "Martin Balsam",
                    "Bồi thẩm viên số 1",
                    "Chủ tọa nhóm bồi thẩm, cố giữ trật tự giữa những cái đầu nóng. Ông muốn ai cũng được nói " +
                    "theo lượt."),
            ]),
        new(
            Title: "Bản danh sách của Schindler",
            OriginalTitle: "Schindler's List",
            ReleaseYear: 1993,
            DurationMinutes: 196,
            AgeRating: "T18",
            Genre: "History",
            Director: "Steven Spielberg",
            ImdbRating: 9.0m,
            Description: new(
                Tagline: "Giữa thời khắc tăm tối nhất, một cái tên trên giấy có thể là cả một cuộc đời.",
                Synopsis:
                    "Trong Thế chiến thứ hai, doanh nhân người Đức Oskar Schindler đến Ba Lan bị chiếm đóng với " +
                    "mong muốn làm giàu. Ông mở xưởng và dùng lao động người Do Thái vì họ là nguồn nhân công rẻ " +
                    "nhất, còn việc giao thiệp với sĩ quan Đức thì ông vốn rất thạo.\n\n" +
                    "Tận mắt chứng kiến sự tàn bạo đối với những con người quanh mình, Schindler dần thay đổi. " +
                    "Cùng người kế toán Itzhak Stern, ông bắt đầu xem nhà xưởng không còn chỉ là nơi sinh lời.",
                Themes: ["chiến tranh", "lòng nhân ái", "lương tâm", "lịch sử"],
                Highlights:
                [
                    "Hình ảnh đen trắng tạo cảm giác chân thực và trang nghiêm như một tư liệu.",
                    "Sự chuyển biến của Schindler được kể từng chút, không tô vẽ thành thánh nhân.",
                    "Một lời nhắc mạnh mẽ về giá trị của từng mạng người.",
                ]),
            Cast:
            [
                new(
                    "Liam Neeson",
                    "Oskar Schindler",
                    "Doanh nhân khéo ăn nói, ham lợi nhuận và thích hưởng thụ. Những gì ông thấy trong chiến " +
                    "tranh buộc ông phải nhìn lại mình."),
                new(
                    "Ben Kingsley",
                    "Itzhak Stern",
                    "Người kế toán Do Thái cẩn trọng, điều hành công việc của xưởng. Ông lặng lẽ tìm cách che " +
                    "chở đồng bào mình."),
                new(
                    "Ralph Fiennes",
                    "Amon Göth",
                    "Sĩ quan SS chỉ huy trại lao động, tàn ác và thất thường. Quyền sinh sát trong tay hắn gieo " +
                    "nỗi khiếp sợ mỗi ngày."),
                new(
                    "Caroline Goodall",
                    "Emilie Schindler",
                    "Vợ của Oskar, hiểu rõ những thói tật của chồng. Bà giữ cho mình sự điềm đạm và tự trọng."),
                new(
                    "Embeth Davidtz",
                    "Helen Hirsch",
                    "Cô gái Do Thái bị buộc làm người giúp việc trong nhà Göth. Từng ngày của cô là một cuộc " +
                    "chịu đựng trong sợ hãi."),
            ]),
        new(
            Title: "Chúa tể những chiếc nhẫn: Hiệp hội nhẫn thần",
            OriginalTitle: "The Lord of the Rings: The Fellowship of the Ring",
            ReleaseYear: 2001,
            DurationMinutes: 178,
            AgeRating: "T13",
            Genre: "Adventure",
            Director: "Peter Jackson",
            ImdbRating: 8.9m,
            Description: new(
                Tagline: "Một chiếc nhẫn nhỏ bé, một hành trình đủ lớn để định đoạt cả Trung Địa.",
                Synopsis:
                    "Ở vùng Shire yên bình, chàng hobbit Frodo được thừa hưởng một chiếc nhẫn tưởng như vô hại. " +
                    "Gandalf nhận ra đó là Nhẫn Chúa của Sauron, thứ mà chúa tể bóng tối đang ráo riết tìm lại " +
                    "để thống trị thế giới.\n\n" +
                    "Cách duy nhất là mang Nhẫn đến ngọn núi lửa nơi nó được rèn ra và tiêu hủy. Frodo lên đường " +
                    "cùng một hội bạn đồng hành gồm hobbit, con người, tiên, người lùn và pháp sư, trong khi sức " +
                    "cám dỗ của chiếc Nhẫn bắt đầu thử thách từng người.",
                Themes: ["phiêu lưu", "tình bạn", "cám dỗ", "lòng dũng cảm"],
                Highlights:
                [
                    "Trung Địa hiện lên rộng lớn, sống động từ làng quê xanh đến hầm sâu tối.",
                    "Khởi đầu lý tưởng cho người chưa từng bước vào thế giới này.",
                    "Mỗi thành viên trong hội đồng hành đều có dấu ấn riêng dễ nhớ.",
                ]),
            Cast:
            [
                new(
                    "Elijah Wood",
                    "Frodo Baggins",
                    "Chàng hobbit trẻ hiền lành bỗng nhận một trọng trách quá lớn. Anh chọn bước đi dù trong " +
                    "lòng đầy sợ hãi."),
                new(
                    "Ian McKellen",
                    "Gandalf",
                    "Pháp sư áo xám, bạn lâu năm của dân hobbit. Ông hiểu rõ hiểm họa của chiếc Nhẫn hơn ai hết."),
                new(
                    "Viggo Mortensen",
                    "Aragorn",
                    "Người lãng du được gọi là Sải Chân Dài, giỏi dò đường và dùng kiếm. Anh mang theo một gốc " +
                    "gác ít người biết."),
                new(
                    "Sean Astin",
                    "Samwise Gamgee",
                    "Người làm vườn của Frodo, thật thà và gan góc. Sam đã quyết là không để bạn đi một mình."),
                new(
                    "Sean Bean",
                    "Boromir",
                    "Chiến binh đến từ Gondor, lo cho số phận quê hương. Anh băn khoăn liệu chiếc Nhẫn có thể " +
                    "trở thành vũ khí."),
                new(
                    "Cate Blanchett",
                    "Galadriel",
                    "Nữ chúa tiên đầy quyền năng của khu rừng Lothlórien. Bà nhìn thấu những điều người khác giấu " +
                    "trong lòng."),
            ]),
        new(
            Title: "Chuyện tào lao",
            OriginalTitle: "Pulp Fiction",
            ReleaseYear: 1994,
            DurationMinutes: 154,
            AgeRating: "T18",
            Genre: "Crime",
            Director: "Quentin Tarantino",
            ImdbRating: 8.8m,
            Description: new(
                Tagline: "Những câu chuyện vặt trong giới giang hồ Los Angeles chẳng bao giờ đi theo đường thẳng.",
                Synopsis:
                    "Hai tay đòi nợ Vincent và Jules vừa đi làm nhiệm vụ cho ông trùm Marsellus vừa tán gẫu về đủ " +
                    "thứ trên đời. Vincent còn được giao một việc khó xử: đưa vợ ông chủ đi chơi một buổi tối.\n\n" +
                    "Ở một góc khác, võ sĩ quyền Anh Butch có toan tính riêng với một trận đấu, còn một đôi tình " +
                    "nhân trộm cướp đang bàn phi vụ ngay trong quán ăn. Các mảnh chuyện được xáo trộn thứ tự rồi " +
                    "dần móc nối vào nhau theo những cách bất ngờ.",
                Themes: ["tội phạm", "hài đen", "tình cờ", "cứu chuộc"],
                Highlights:
                [
                    "Lời thoại dí dỏm, chuyện phiếm mà nghe mãi không chán.",
                    "Cấu trúc đảo trật tự thời gian khiến người xem thích thú tự ghép nối.",
                    "Samuel L. Jackson và John Travolta là cặp bài trùng rất có duyên.",
                ]),
            Cast:
            [
                new(
                    "John Travolta",
                    "Vincent Vega",
                    "Tay đàn em ung dung, vừa trở về sau thời gian ở châu Âu. Anh hay gặp rắc rối đúng lúc lơ " +
                    "là nhất."),
                new(
                    "Samuel L. Jackson",
                    "Jules Winnfield",
                    "Cộng sự của Vincent, nói năng hùng hồn và đầy uy lực. Anh bắt đầu nghĩ lại về con đường " +
                    "mình đang đi."),
                new(
                    "Uma Thurman",
                    "Mia Wallace",
                    "Vợ của Marsellus, sắc sảo và ưa phá cách. Một buổi tối đi cùng cô hiếm khi trôi qua bình " +
                    "lặng."),
                new(
                    "Bruce Willis",
                    "Butch Coolidge",
                    "Võ sĩ đã qua thời đỉnh cao, cứng đầu và trọng kỷ vật gia đình. Anh muốn tự quyết tương lai " +
                    "của mình."),
                new(
                    "Ving Rhames",
                    "Marsellus Wallace",
                    "Ông trùm mà ai trong giới cũng phải dè chừng. Các câu chuyện trong phim ít nhiều đều dính " +
                    "đến ông."),
                new(
                    "Tim Roth",
                    "Pumpkin",
                    "Tên cướp vặt lắm lời, đang tính chuyện đổi kiểu làm ăn. Anh ta hành động cùng người tình " +
                    "của mình."),
            ]),
        new(
            Title: "Chúa tể những chiếc nhẫn: Hai tòa tháp",
            OriginalTitle: "The Lord of the Rings: The Two Towers",
            ReleaseYear: 2002,
            DurationMinutes: 179,
            AgeRating: "T13",
            Genre: "Adventure",
            Director: "Peter Jackson",
            ImdbRating: 8.8m,
            Description: new(
                Tagline: "Hội đồng hành đã chia đôi ngả, nhưng cuộc chiến chống bóng tối chỉ mới bắt đầu.",
                Synopsis:
                    "Frodo và Sam tiếp tục tiến về Mordor và bắt gặp Gollum, kẻ từng sở hữu chiếc Nhẫn. Họ buộc " +
                    "phải để hắn dẫn đường, dù không biết nên tin hắn đến đâu.\n\n" +
                    "Trong khi đó, Aragorn cùng các bạn đến vương quốc Rohan, nơi vua Théoden và dân chúng đang bị " +
                    "đe dọa bởi đạo quân của phù thủy Saruman. Pháo đài Helm's Deep trở thành chỗ dựa để con " +
                    "người chống đỡ trước một kẻ địch đông hơn gấp bội.",
                Themes: ["chiến tranh", "lòng trung thành", "hy vọng", "cám dỗ"],
                Highlights:
                [
                    "Trận Helm's Deep trong đêm mưa là một đại cảnh được dàn dựng công phu.",
                    "Gollum sống động, vừa đáng sợ vừa đáng thương trong cuộc giằng co nội tâm.",
                    "Vương quốc Rohan mở thêm một vùng đất giàu bản sắc của Trung Địa.",
                ]),
            Cast:
            [
                new(
                    "Elijah Wood",
                    "Frodo Baggins",
                    "Người mang Nhẫn, ngày càng cảm nhận rõ sức nặng của nó. Anh thương cảm cho Gollum vì thấy " +
                    "ở hắn tương lai của mình."),
                new(
                    "Ian McKellen",
                    "Gandalf",
                    "Vị pháp sư dày dạn, người nhìn được toàn cục cuộc chiến. Lời khuyên của ông thắp lại ý chí " +
                    "cho những ai đang nản."),
                new(
                    "Viggo Mortensen",
                    "Aragorn",
                    "Kiếm sĩ quả cảm, dần được mọi người trông cậy như một thủ lĩnh. Anh không bỏ rơi bạn bè " +
                    "lúc nguy nan."),
                new(
                    "Sean Astin",
                    "Samwise Gamgee",
                    "Người bạn trung thành, luôn cảnh giác với Gollum. Sam nhắc Frodo nhớ vì sao họ phải đi tiếp."),
                new(
                    "Andy Serkis",
                    "Gollum / Sméagol",
                    "Một thân xác mang hai tiếng nói đối chọi nhau. Phần Sméagol muốn làm lành, phần Gollum chỉ " +
                    "khao khát chiếc Nhẫn."),
                new(
                    "Bernard Hill",
                    "Théoden",
                    "Vua xứ Rohan, mang trên vai sự an nguy của cả dân tộc. Ông phải tìm lại khí phách giữa thời " +
                    "loạn."),
            ]),
    ];
}

internal sealed record SeedMovie(
    string Title,
    string OriginalTitle,
    int ReleaseYear,
    int DurationMinutes,
    string AgeRating,
    string Genre,
    string Director,
    decimal ImdbRating,
    SeedDescription Description,
    IReadOnlyList<SeedCastMember> Cast);

internal sealed record SeedDescription(
    string Tagline,
    string Synopsis,
    IReadOnlyList<string> Themes,
    IReadOnlyList<string> Highlights);

internal sealed record SeedCastMember(string ActorName, string CharacterName, string CharacterDescription);
