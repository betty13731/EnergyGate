<?php
class Model_DevGrp extends Zend_Db_Table
{

    protected $_name = 'dev_to_grop';
    //protected $_primary = 'device_id';
 

    public function getDevByGroup($id)
    {
	$sql = $this->getAdapter()->select()
                    ->from($this->_name)
                    ->where("group_id=$id");
        /*echo $sql->__toString();*/
        $rows = $this->getAdapter()->query($sql)->fetchAll();
        return $rows;
    }

}
 