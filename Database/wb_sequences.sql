-- 채번 테이블 + 채번 함수 wb_nextval (영수번호 AARCP_SEQ)
CREATE TABLE `wb_sequences` (
  `name`         varchar(50) NOT NULL COMMENT '시퀀스 이름',
  `current_val`  bigint NOT NULL DEFAULT '0' COMMENT '현재 값',
  `increment_by` int NOT NULL DEFAULT '1'    COMMENT '증가값',
  PRIMARY KEY (`name`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci COMMENT='채번';

-- 영수번호 시퀀스 (기존 운영 DB 에 영수가 있으면 current_val 을 MAX(RcpNo) 로 맞출 것)
INSERT INTO `wb_sequences` (`name`, `current_val`, `increment_by`) VALUES ('AARCP_SEQ', 0, 1);

DELIMITER $$
CREATE FUNCTION `wb_nextval`(seq_name VARCHAR(50)) RETURNS bigint
    MODIFIES SQL DATA
BEGIN
    UPDATE wb_sequences
       SET current_val = LAST_INSERT_ID(current_val + increment_by)
     WHERE name = seq_name;
    RETURN LAST_INSERT_ID();
END$$
DELIMITER ;
